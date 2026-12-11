using SpectroscopicAnalysis.Host.Workflow;

namespace SpectroscopicAnalysis.Host.RobotMonitor;

/// <summary>
/// 机器人运动规划器（纯 C# 计算核心，xUnit 可测）：
/// 关键帧插值 + 两类驱动源——
/// ① 工作流编排：按 WorkflowSnapshot.TaskState 播放对应工位动作序列（本期主驱动，用户选定方案）；
/// ② 手动点位：MoveTo(点位名) 立即从当前位姿接管转向目标点（按钮演示）。
/// 工作流状态变化优先于手动队列：新状态到来时重排队列；Failed 冻结一切运动，新指令/新任务解冻。
/// 单线程使用约定：ApplyWorkflowState / MoveTo / Advance 均在 UI 线程调用（由 ViewModel 保证）。
/// </summary>
public sealed class RobotMotionPlanner
{
    /// <summary>插值段：起点位姿 → 终点位姿，段内按 smoothstep 缓动；起点=终点时为「驻留段」（时长即停留）。</summary>
    private sealed record Segment(RobotPose Start, RobotPose End, double DurationSeconds, string ActionText);

    /// <summary>待执行的插值段队列（当前段执行完毕后依次出队）。</summary>
    private readonly Queue<Segment> _queue = new();

    /// <summary>当前插值段（进行中）。</summary>
    private Segment? _current;

    /// <summary>当前段已推进秒数。</summary>
    private double _currentElapsed;

    /// <summary>冻结标志（工作流 Failed 时置位：不推进任何插值，视觉表达急停；新指令/新任务解冻）。</summary>
    private bool _frozen;

    /// <summary>当前位姿（Advance 后刷新）。</summary>
    public RobotPose Current { get; private set; } = RobotPose.Home;

    /// <summary>当前动作文案（静止时「待机」；运动/驻留中显示动作名）。</summary>
    public string CurrentAction { get; private set; } = "待机";

    /// <summary>是否运动中（有待执行段或当前段未走完；冻结时恒 false）。</summary>
    public bool IsMoving => !_frozen && (_current is not null || _queue.Count > 0);

    /// <summary>手动移动到指定点位（未知点位忽略并返回 false）。立即从当前插值位姿接管运动，清空既有队列。</summary>
    public bool MoveTo(string stationName)
    {
        if (!RobotStations.TryGet(stationName, out var target))
        {
            return false;
        }

        var start = CurrentInterpolated();
        _current = new Segment(start, target, RobotStations.MoveDuration(start, target), $"移动至{stationName}");
        _currentElapsed = 0;
        _queue.Clear();
        _frozen = false;
        CurrentAction = _current.ActionText;
        return true;
    }

    /// <summary>
    /// 按工作流状态编排动作序列（状态机常量见 WorkflowStates.TaskState）。
    /// 相同状态的重复调用不重复编排（主循环 500ms 一次的快照推送会重复触发）。
    /// </summary>
    public void ApplyWorkflowState(string taskState)
    {
        if (taskState == _lastAppliedState && taskState is not (TaskState.Completed or TaskState.Idle))
        {
            return;   // 同状态幂等；Completed/Idle 不记忆（连续任务间两次完成都要回原点）
        }

        _lastAppliedState = taskState;
        switch (taskState)
        {
            // 失败：立即冻结（停在当前插值位置，文案切换为异常停止）
            case TaskState.Failed:
                _queue.Clear();
                _frozen = true;
                CurrentAction = "异常停止";
                return;
            // 已下发：不打断进行中动作（原点待命由前一状态序列自然收尾）
            case TaskState.Registered:
                return;
            // 准备中（抓取）：抓取位 → 驻留 → 原点
            case TaskState.Preparing:
                EnqueueSequence("抓取", ("抓取位", 0.6), ("原点", 0.0));
                break;
            // 铣削中：铣削位驻留 → 原点（人工上下料演示）
            case TaskState.Milling:
                EnqueueSequence("铣削上下料", ("铣削位", 1.0), ("原点", 0.0));
                break;
            // 放置中（放置/激发）：SCT 放置位驻留 → 原点
            case TaskState.Placing:
                EnqueueSequence("放置激发", ("SCT放置位", 1.2), ("原点", 0.0));
                break;
            // 激发分析中：回原点等待
            case TaskState.Analyzing:
                EnqueueSequence("等待分析", ("原点", 0.0));
                break;
            // 归档中：归档位驻留 → 原点
            case TaskState.Archiving:
                EnqueueSequence("归档", ("归档位", 0.8), ("原点", 0.0));
                break;
            // 完成 / 空闲：回原点（并解除冻结——失败后人工复位或新任务自然恢复）
            case TaskState.Completed:
                EnqueueSequence("任务完成", ("原点", 0.0));
                break;
            case TaskState.Idle:
                EnqueueSequence("待机", ("原点", 0.0));
                break;
        }

        _frozen = false;
    }

    /// <summary>上一次应用的工作流状态（同状态幂等用）。</summary>
    private string? _lastAppliedState;

    /// <summary>
    /// 推进时钟（UI 定时器调用，deltaSeconds 为距上次推进的秒数），刷新 Current/CurrentAction。
    /// 冻结时不推进（位姿保持，视觉急停）。
    /// </summary>
    public void Advance(double deltaSeconds)
    {
        if (deltaSeconds <= 0 || _frozen)
        {
            return;
        }

        var remaining = deltaSeconds;
        while (remaining > 0)
        {
            if (_current is null)
            {
                if (_queue.Count == 0)
                {
                    break;
                }

                _current = _queue.Dequeue();
                _currentElapsed = 0;
                CurrentAction = _current.ActionText;
            }

            var seg = _current!;
            var remainInSegment = seg.DurationSeconds - _currentElapsed;
            var step = Math.Min(remaining, remainInSegment);
            _currentElapsed += step;
            remaining -= step;
            var t = Smoothstep(Math.Clamp(_currentElapsed / Math.Max(seg.DurationSeconds, 1e-6), 0, 1));
            Current = Lerp(seg.Start, seg.End, t);

            if (_currentElapsed >= seg.DurationSeconds)
            {
                _current = null;
                if (_queue.Count == 0)
                {
                    CurrentAction = "待机";
                }
            }
        }
    }

    /// <summary>当前实际位姿：无进行中段取 Current；有段则取段内插值位置（MoveTo 平滑转向用）。</summary>
    private RobotPose CurrentInterpolated()
    {
        if (_current is null)
        {
            return Current;
        }

        var seg = _current;
        var t = Smoothstep(Math.Clamp(_currentElapsed / Math.Max(seg.DurationSeconds, 1e-6), 0, 1));
        return Lerp(seg.Start, seg.End, t);
    }

    /// <summary>
    /// 按「点位 + 驻留时长」序列编排动作（actionText 为整段动作名）。
    /// 序列首段从段边界衔接（进行中段走完终点后开始，不中途转向）；后续段依次首尾相接。
    /// </summary>
    private void EnqueueSequence(string actionText, params (string Station, double DwellSeconds)[] steps)
    {
        _queue.Clear();
        var startPose = _current?.End ?? Current;
        foreach (var (station, dwell) in steps)
        {
            if (!RobotStations.TryGet(station, out var target))
            {
                continue;
            }

            _queue.Enqueue(new Segment(startPose, target, RobotStations.MoveDuration(startPose, target), actionText));
            startPose = target;
            if (dwell > 0)
            {
                _queue.Enqueue(new Segment(target, target, dwell, $"{actionText}·驻留"));
            }
        }

        if (_current is null && _queue.Count > 0)
        {
            _current = _queue.Dequeue();
            _currentElapsed = 0;
            CurrentAction = _current.ActionText;
        }
    }

    /// <summary>关节角线性插值。</summary>
    internal static RobotPose Lerp(in RobotPose a, in RobotPose b, double t) => new(
        a.J1 + (b.J1 - a.J1) * t,
        a.J2 + (b.J2 - a.J2) * t,
        a.J3 + (b.J3 - a.J3) * t,
        a.J4 + (b.J4 - a.J4) * t,
        a.J5 + (b.J5 - a.J5) * t,
        a.J6 + (b.J6 - a.J6) * t);

    /// <summary>smoothstep 缓动（0→1，端点零速度）。</summary>
    internal static double Smoothstep(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
