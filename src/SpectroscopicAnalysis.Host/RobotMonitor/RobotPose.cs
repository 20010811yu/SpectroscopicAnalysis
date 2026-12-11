namespace SpectroscopicAnalysis.Host.RobotMonitor;

/// <summary>
/// 机器人关节位姿（POCO，6 轴关节角，单位度）。
/// 本期 J4–J6 演示动画中使用有限（腕部三轴模型简化），字段保留为将来真实关节遥测跟随预留
/// （协议 100 状态报文扩展 J1–J6 后可直接换源，见开发规范 RobotMonitor 模块说明）。
/// </summary>
public readonly record struct RobotPose(double J1, double J2, double J3, double J4, double J5, double J6)
{
    /// <summary>机械零位（对应模型装配位姿：立臂竖直、腕部前伸）。</summary>
    public static readonly RobotPose Home = new();

    /// <summary>按关节序号取值（index 0–5 → J1–J6；越界抛异常，调用方保证）。</summary>
    public double this[int index] => index switch
    {
        0 => J1,
        1 => J2,
        2 => J3,
        3 => J4,
        4 => J5,
        5 => J6,
        _ => throw new ArgumentOutOfRangeException(nameof(index), index, "关节序号须在 0–5"),
    };

    /// <summary>两关节角的最大绝对差（运动时长按此缩放，单位度）。</summary>
    public double MaxDelta(in RobotPose other)
    {
        var max = 0.0;
        for (var i = 0; i < 6; i++)
        {
            var d = Math.Abs(this[i] - other[i]);
            if (d > max)
            {
                max = d;
            }
        }

        return max;
    }
}
