namespace SpectroscopicAnalysis.Host.RobotMonitor;

/// <summary>
/// 虚拟工位定义：场景标记坐标（装配位姿世界系 mm）+ 对应关节姿态组。
/// 姿态经 FK 正解网格搜索反推（tools/robot-assets/fk_tool.py），使法兰盘精确落在标记坐标。
/// </summary>
/// <param name="Name">工位名（按钮文案）。</param>
/// <param name="Transit">接近姿态：法兰悬停在标记正上方 140mm（过渡/完成停留位）。</param>
/// <param name="Work">工作姿态：法兰落到标记（抓取/放置/压下语义）。</param>
/// <param name="DwellSeconds">工作位驻留时长（作业语义的停顿）。</param>
/// <param name="MarkerX">标记 X（mm）。</param>
/// <param name="MarkerY">标记 Y（mm）。</param>
/// <param name="MarkerZ">标记 Z（mm，法兰对位点高度）。</param>
public sealed record StationPoint(
    string Name,
    RobotPose Transit,
    RobotPose Work,
    double DwellSeconds,
    double MarkerX,
    double MarkerY,
    double MarkerZ);

/// <summary>
/// 机器人虚拟工位库：按钮名 → 场景坐标 + 姿态组。
/// 布局围绕机器人（面向 +X）按方位角展开：抓取位(-34°) / SCT放置位(-12°) / 光谱仪位(+10°) /
/// 归档位(+25°) / 铣削位(+41°)；半径与高度按臂展 FK 可达域取值（570-640mm，300-560mm）。
/// </summary>
public static class RobotStations
{
    /// <summary>演示动作角速度上限（度/秒）：单段运动时长 = 最大关节差 / 速度，再夹取 [0.8, 2.5] 秒。</summary>
    public const double DegreesPerSecond = 45.0;
    public const double MinMoveSeconds = 0.8;
    public const double MaxMoveSeconds = 2.5;

    /// <summary>点位定义（顺序即界面按钮顺序）。</summary>
    public static readonly IReadOnlyList<StationPoint> Points = new List<StationPoint>
    {
        new("原点", RobotPose.Home, RobotPose.Home, 0.0, 0.0, 0.0, 0.0),
        new("抓取位",
            new RobotPose(J1: -38, J2: 58, J3: -23, J4: 0, J5: 50, J6: 0),
            new RobotPose(J1: -38, J2: 28, J3: 24, J4: 0, J5: 21.5, J6: 0),
            0.8, 489, -327, 320),
        new("铣削位",
            new RobotPose(J1: 44, J2: 25.5, J3: 7.5, J4: 0, J5: 41, J6: 0),
            new RobotPose(J1: 44, J2: 32.5, J3: 12, J4: 0, J5: 34, J6: 0),
            1.0, 432, 369, 430),
        new("光谱仪位",
            new RobotPose(J1: 10, J2: 27.5, J3: -13, J4: 0, J5: 50.5, J6: 0),
            new RobotPose(J1: 10, J2: 28, J3: -1, J4: 0, J5: 37, J6: 0),
            1.2, 552, 92, 500),
        new("SCT放置位",
            new RobotPose(J1: -14, J2: 50, J3: -47.5, J4: 0, J5: 82.5, J6: 0),
            new RobotPose(J1: -14, J2: 13.5, J3: 13.5, J4: 0, J5: 16, J6: 0),
            1.2, 621, -128, 560),
        new("归档位",
            new RobotPose(J1: 28, J2: 15, J3: 24.5, J4: 0, J5: 19, J6: 0),
            new RobotPose(J1: 28, J2: 23, J3: 27.5, J4: 0, J5: 16.5, J6: 0),
            0.8, 547, 249, 301),
    };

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
}
