namespace SpectroscopicAnalysis.Host.RobotMonitor;

/// <summary>
/// 虚拟工位定义：场景标记坐标（装配位姿世界系 mm）+ 对应关节姿态组。
/// 姿态由 <see cref="RobotKinematics.SolveReach"/> 按标记坐标精确反解（误差 < 0.001mm），
/// Work 落在标记点、Transit 悬停在标记正上方 140mm。
/// </summary>
/// <param name="Name">工位名（按钮文案）。</param>
/// <param name="Transit">接近姿态：法兰悬停在标记正上方 140mm（过渡/完成停留位）。</param>
/// <param name="Work">工作姿态：法兰落到标记（抓取/放置/压下语义）。</param>
/// <param name="DwellSeconds">工作位驻留时长（作业语义的停顿）。</param>
/// <param name="MarkerX">标记 X（mm）。</param>
/// <param name="MarkerY">标记 Y（mm）。</param>
/// <param name="MarkerZ">标记 Z（mm，法兰对位点高度）。</param>
/// <param name="Pre">预接近姿态（可选）：货位类点位水平插入路径起点（货位外侧），避免关节插值直穿货架。</param>
public sealed record StationPoint(
    string Name,
    RobotPose Transit,
    RobotPose Work,
    double DwellSeconds,
    double MarkerX,
    double MarkerY,
    double MarkerZ,
    RobotPose? Pre = null);

/// <summary>
/// 机器人虚拟工位库：按钮名 → 场景坐标 + 姿态组。
/// 布局围绕机器人（面向 +X）按方位角展开：抓取位 / SCT放置位 / 光谱仪位 / 归档位 / 铣削位；
/// 半径与高度按臂展 FK 可达域取值（570-640mm，300-560mm）。
/// 工作/接近姿态在静态初始化时由标记坐标经 IK 精确解算（seed 取 fk_tool 网格搜索的历史近似值，
/// 用于锁定肘部构型分支），保证法兰盘精确落在标记上（<see cref="RobotKinematics"/>）。
/// </summary>
public static class RobotStations
{
    /// <summary>演示动作角速度上限（度/秒）：单段运动时长 = 最大关节差 / 速度，再夹取 [0.8, 2.5] 秒。</summary>
    public const double DegreesPerSecond = 45.0;
    public const double MinMoveSeconds = 0.8;
    public const double MaxMoveSeconds = 2.5;

    /// <summary>接近位悬停高度（标记正上方，mm）。</summary>
    public const double TransitHoverHeight = 140.0;

    /// <summary>点位定义（顺序即界面按钮顺序）。姿态解算失败的工位抛异常（布局改动必须重新确认可达性，不允许静默错位）。</summary>
    public static readonly IReadOnlyList<StationPoint> Points = BuildPoints();

    /// <summary>按名称取工位（未登记返回 false，调用方记录日志忽略）。</summary>
    public static bool TryGet(string name, out StationPoint point)
    {
        foreach (var p in Points)
        {
            if (string.Equals(p.Name, name, StringComparison.Ordinal))
            {
                point = p;
                return true;
            }
        }

        point = Points[0];
        return false;
    }

    /// <summary>按关节角差计算单段运动时长（秒，夹取到 [MinMoveSeconds, MaxMoveSeconds]）。</summary>
    public static double MoveDuration(in RobotPose from, in RobotPose to)
    {
        var seconds = from.MaxDelta(to) / DegreesPerSecond;
        return Math.Clamp(seconds, MinMoveSeconds, MaxMoveSeconds);
    }

    /// <summary>
    /// 构建工位定义：Work = IK(标记)，Transit = IK(标记上方 140mm)。
    /// seed 取历史 fk_tool 网格搜索近似姿态（锁定肘部构型分支，避免反解翻转臂型导致路径突变）。
    /// </summary>
    private static IReadOnlyList<StationPoint> BuildPoints()
    {
        // 标记坐标为布局真值；seed 为历史 fk_tool 网格搜索近似工作姿态（仅作 IK 初值）
        (string Name, double Mx, double My, double Mz, double Dwell, RobotPose SeedWork)[] defs =
        [
            ("原点", 0.0, 0.0, 0.0, 0.0, RobotPose.Home),
            ("抓取位", 489, -327, 320, 0.8, new RobotPose(-38, 28, 24, 0, 21.5, 0)),
            ("铣削位", 432, 369, 430, 1.0, new RobotPose(44, 32.5, 12, 0, 34, 0)),
            ("光谱仪位", 552, 92, 500, 1.2, new RobotPose(10, 28, -1, 0, 37, 0)),
            ("SCT放置位", 621, -128, 560, 1.2, new RobotPose(-14, 13.5, 13.5, 0, 16, 0)),
            ("归档位", 547, 249, 301, 0.8, new RobotPose(28, 23, 27.5, 0, 16.5, 0)),
        ];

        var points = new List<StationPoint>(defs.Length);
        foreach (var (name, mx, my, mz, dwell, seedWork) in defs)
        {
            // 原点无作业语义（BuildStationGesture 以零标记判定），直接用机械零位
            if (mx == 0 && my == 0 && mz == 0)
            {
                points.Add(new StationPoint(name, RobotPose.Home, RobotPose.Home, dwell, mx, my, mz));
                continue;
            }

            var work = RobotKinematics.SolveReach(mx, my, mz, seedWork)
                ?? throw new InvalidOperationException($"工位「{name}」工作姿态反解失败：标记 ({mx},{my},{mz}) 超出可达域");
            var transit = RobotKinematics.SolveReach(mx, my, mz + TransitHoverHeight, work)
                ?? throw new InvalidOperationException($"工位「{name}」接近姿态反解失败：标记 ({mx},{my},{mz}) 上方悬停位超出可达域");
            points.Add(new StationPoint(name, transit, work, dwell, mx, my, mz));
        }

        // 货架货位点（货架 1 A01–E05 / 货架 2 P01–P25，坐标见 RackLayout）：
        // 抓取语义同工位，另解算预接近姿态（货位外侧水平插入路径起点，避免穿模）：
        // 动作序列 = 前往→预接近→悬停→下探到位→驻留→抬起
        foreach (var slot in RackLayout.Slots())
        {
            // seed 取腕部弯曲构型：解算收敛到 J5 大角度分支，腕部视觉明显下压（落点精度不受分支影响）
            var seed = new RobotPose(0, 35, 20, 0, 75, 0);
            var work = RobotKinematics.SolveReach(slot.X, slot.Y, slot.Z, seed)
                ?? throw new InvalidOperationException($"货位「{slot.Name}」抓取姿态反解失败：({slot.X:F0},{slot.Y:F0},{slot.Z:F0}) 超出可达域");
            var transit = RobotKinematics.SolveReach(slot.X, slot.Y, slot.Z + TransitHoverHeight, work)
                ?? throw new InvalidOperationException($"货位「{slot.Name}」接近姿态反解失败：货位上方悬停位超出可达域");
            var pre = RobotKinematics.SolveReach(slot.PreX, slot.PreY, slot.PreZ, work)
                ?? throw new InvalidOperationException($"货位「{slot.Name}」预接近姿态反解失败：({slot.PreX:F0},{slot.PreY:F0}) 超出可达域");
            points.Add(new StationPoint(slot.Name, transit, work, 0.8, slot.X, slot.Y, slot.Z, pre));
        }

        return points;
    }
}
