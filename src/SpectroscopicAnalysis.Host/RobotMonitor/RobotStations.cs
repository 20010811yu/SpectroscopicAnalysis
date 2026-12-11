namespace SpectroscopicAnalysis.Host.RobotMonitor;

/// <summary>
/// 机器人预设点位库（演示动画点位：名称 → 关节角）。
/// 关节角为目视调校的演示值（角度均在安全展示范围 ±45° 内，不做正解校验）；
/// 与工作流工位对应：抓取位(SCT 货架取样) / 铣削位 / 光谱仪位 / SCT 放置位 / 归档位(分析样货架)。
/// </summary>
public static class RobotStations
{
    /// <summary>演示动作角速度上限（度/秒）：单段运动时长 = 最大关节差 / 速度，再夹取 [0.8, 2.5] 秒。</summary>
    public const double DegreesPerSecond = 45.0;
    public const double MinMoveSeconds = 0.8;
    public const double MaxMoveSeconds = 2.5;

    /// <summary>点位定义（名称即按钮文案；顺序即界面按钮顺序）。</summary>
    public static readonly IReadOnlyList<(string Name, RobotPose Pose)> Points = new List<(string, RobotPose)>
    {
        ("原点", RobotPose.Home),
        ("抓取位", new RobotPose(J1: -38, J2: -18, J3: -25, J4: 0, J5: 45, J6: 0)),
        ("铣削位", new RobotPose(J1: 42, J2: -8, J3: -18, J4: 0, J5: 40, J6: 0)),
        ("光谱仪位", new RobotPose(J1: 12, J2: -30, J3: -38, J4: 0, J5: 55, J6: 0)),
        ("SCT放置位", new RobotPose(J1: -12, J2: -35, J3: -30, J4: 0, J5: 60, J6: 0)),
        ("归档位", new RobotPose(J1: 30, J2: -25, J3: -28, J4: 0, J5: 50, J6: 0)),
    };

    /// <summary>按名称取点位（未登记返回 false，调用方记录日志忽略）。</summary>
    public static bool TryGet(string name, out RobotPose pose)
    {
        foreach (var (pointName, pointPose) in Points)
        {
            if (string.Equals(pointName, name, StringComparison.Ordinal))
            {
                pose = pointPose;
                return true;
            }
        }

        pose = default;
        return false;
    }

    /// <summary>按关节角差计算单段运动时长（秒，夹取到 [MinMoveSeconds, MaxMoveSeconds]）。</summary>
    public static double MoveDuration(in RobotPose from, in RobotPose to)
    {
        var seconds = from.MaxDelta(to) / DegreesPerSecond;
        return Math.Clamp(seconds, MinMoveSeconds, MaxMoveSeconds);
    }
}
