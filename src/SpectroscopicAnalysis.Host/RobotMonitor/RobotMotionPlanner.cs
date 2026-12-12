using SpectroscopicAnalysis.Host.Workflow;

namespace SpectroscopicAnalysis.Host.RobotMonitor;

/// <summary>
/// 机器人运动规划器（纯 C# 计算核心，xUnit 可测）：
/// 关键帧插值 + 两类驱动源——
/// ① 工作流编排：按 WorkflowSnapshot.TaskState 播放对应工位动作序列（本期主驱动，用户选定方案）；
/// ② 手动点位：MoveTo(点位名) 播放完整作业动作（前往接近位→下降到位→驻留作业→抬起）。
/// 每个工位对应场景中的虚拟位置标记（RobotStations.StationPoint 坐标），动作即「到虚拟位置执行作业」。
/// 工作流状态变化优先于手动队列：新状态到来时重排队列；Failed 冻结一切运动，新指令/新任务解冻。
/// 单线程使用约定：ApplyWorkflowState / MoveTo / Advance 均在 UI 线程调用（由 ViewModel 保证）。
/// </summary>
public sealed class RobotMotionPlanner
{
    /// <summary>插值段：起点位姿 → 终点位姿，段内按 smoothstep 缓动；起点=终点时为「驻留段」（时长即停留）。</summary>
    private sealed record Segment(
        RobotPose Start, RobotPose End, double DurationSeconds, string ActionText, string? StationName = null);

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

    /// <summary>当前作业工位名（在工位动作序列中非空；用于场景标记高亮；原点/空闲为 null）。</summary>
    public string? CurrentStationName { get; private set; }

    /// <summary>是否运动中（有待执行段或当前段未走完；冻结时恒 false）。</summary>
    public bool IsMoving => !_frozen && (_current is not null || _queue.Count > 0);

    /// <summary>手动执行工位作业（未知点位忽略并返回 false）。立即从当前插值位姿接管：前往→到位→作业→抬起。
    /// 手动序列未走完期间，工作流编排挂起（仅 Failed 急停可打断）。</summary>
    public bool MoveTo(string stationName)
    {
        if (!RobotStations.TryGet(stationName, out var station))
        {
            return false;
        }

        _queue.Clear();
        var start = CurrentInterpolated();
        foreach (var seg in BuildStationGesture(start, station))
        {
            _queue.Enqueue(seg);
        }

        _current = _queue.Dequeue();
        _currentElapsed = 0;
        _frozen = false;
        _manualPending = true;
        CurrentAction = _current.ActionText;
        CurrentStationName = _current.StationName;
        return true;
    }

    /// <summary>手动作业序列未走完标志（Advance 耗尽队列时清除；期间工作流编排挂起）。</summary>
    private bool _manualPending;

    /// <summary>
    /// 按工作流状态编排动作序列（状态机常量见 WorkflowStates.TaskState）。
    /// 相同状态的重复调用不重复编排（主循环 500ms 一次的快照推送会重复触发）；
    /// 手动作业未走完时仅响应 Failed 急停，其余状态跳过（保持手动演示完整）。
    /// </summary>
    public void ApplyWorkflowState(string taskState)
    {
        if (_manualPending && taskState != TaskState.Failed)
        {
            // 手动优先：跳过编排（仍记录状态避免手动结束后重复补放过期序列）
            _lastAppliedState = taskState;
            return;
        }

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
            // 准备中（抓取）：抓取位完整作业 → 原点
            case TaskState.Preparing:
                EnqueueSequence("抓取位", "原点");
                break;
            // 铣削中：铣削位作业 → 原点（人工上下料演示）
            case TaskState.Milling:
                EnqueueSequence("铣削位", "原点");
                break;
            // 放置中（放置/激发）：SCT 放置位作业 → 原点
            case TaskState.Placing:
                EnqueueSequence("SCT放置位", "原点");
                break;
            // 激发分析中：回原点等待
            case TaskState.Analyzing:
                EnqueueSequence("原点");
                break;
            // 归档中：归档位作业 → 原点
            case TaskState.Archiving:
                EnqueueSequence("归档位", "原点");
                break;
            // 完成 / 空闲：回原点（并解除冻结——失败后人工复位或新任务自然恢复）
            case TaskState.Completed:
                EnqueueSequence("原点");
                break;
            case TaskState.Idle:
                EnqueueSequence("原点");
                break;
        }

        _frozen = false;
    }

    /// <summary>上一次应用的工作流状态（同状态幂等用）。</summary>
    private string? _lastAppliedState;

    /// <summary>
    /// 推进时钟（UI 定时器调用，deltaSeconds 为距上次推进的秒数），刷新 Current/CurrentAction/CurrentStationName。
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
                CurrentStationName = _current.StationName;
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
                    CurrentStationName = null;
                    _manualPending = false;
                }
            }
        }
    }

    /// <summary>当前实际位姿：无进行中段取 Current；有段则取段内插值位置（平滑转向用）。</summary>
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
    /// 工位作业动作段序列：前往接近位 →（有预接近位时先到货位外侧再水平插入）→ 下降到位 → 驻留作业 → 抬回接近位。
    /// startPose 为段边界起点（进行中段取其终点）；原点工位无作业语义，仅前往（不抬臂）。
    /// </summary>
    private static List<Segment> BuildStationGesture(RobotPose startPose, StationPoint station)
    {
        var segments = new List<Segment>();
        var isHome = station.MarkerX == 0 && station.MarkerY == 0 && station.MarkerZ == 0;
        segments.Add(new Segment(startPose, station.Transit,
            RobotStations.MoveDuration(startPose, station.Transit), $"前往{station.Name}",
            isHome ? null : station.Name));
        if (isHome)
        {
            return segments;
        }

        // 预接近段：货位类点位先到外侧过渡点再水平插入悬停位（避免关节插值直穿货架结构）
        if (station.Pre is { } pre)
        {
            segments.Add(new Segment(station.Transit, pre,
                RobotStations.MoveDuration(station.Transit, pre), $"{station.Name}·接近", station.Name));
            segments.Add(new Segment(pre, station.Transit,
                RobotStations.MoveDuration(pre, station.Transit), $"{station.Name}·插入", station.Name));
        }

        segments.Add(new Segment(station.Transit, station.Work,
            RobotStations.MoveDuration(station.Transit, station.Work), $"{station.Name}·到位", station.Name));
        if (station.DwellSeconds > 0)
        {
            segments.Add(new Segment(station.Work, station.Work, station.DwellSeconds,
                $"{station.Name}·作业", station.Name));
        }

        segments.Add(new Segment(station.Work, station.Transit,
            RobotStations.MoveDuration(station.Work, station.Transit), $"{station.Name}·抬起", station.Name));
        return segments;
    }

    /// <summary>
    /// 按「工位名序列」编排动作：序列首段从段边界衔接（进行中段走完终点后开始，不中途转向）；
    /// 末位工位播放完整作业动作（到位→驻留→抬起），中间工位与原点只前往（保持流程节奏）。
    /// </summary>
    private void EnqueueSequence(params string[] stations)
    {
        _queue.Clear();
        var startPose = _current?.End ?? Current;
        foreach (var stationName in stations)
        {
            if (!RobotStations.TryGet(stationName, out var station))
            {
                continue;
            }

            var isHome = station.MarkerX == 0 && station.MarkerY == 0 && station.MarkerZ == 0;
            var isLast = stationName == stations[^1];
            var gesture = BuildStationGesture(startPose, station);
            if (isHome || !isLast)
            {
                gesture = [gesture[0]];   // 只保留前往段（作业语义仅保留给末位真实工位）
            }

            foreach (var seg in gesture)
            {
                _queue.Enqueue(seg);
                startPose = seg.End;
            }
        }

        if (_current is null && _queue.Count > 0)
        {
            _current = _queue.Dequeue();
            _currentElapsed = 0;
            CurrentAction = _current.ActionText;
            CurrentStationName = _current.StationName;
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
