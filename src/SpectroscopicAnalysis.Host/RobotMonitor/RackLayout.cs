namespace SpectroscopicAnalysis.Host.RobotMonitor;

/// <summary>
/// 货架布局定义（3D 示意与抓取点位共用，装配位姿世界系 mm，参照设备实照侧面/正面图）：
/// 两排平直货架，货架 1（A01–E05）在 +Y 侧、货架 2（P01–P25）在 -Y 侧，托板伸向机器人。
/// 每货架 5 列（垂直立柱，沿 Y 间距 110）× 5 层（水平悬臂托板，层间距 115）。
/// 样品平放于托板上，抓取点位 = 托板中心上方（法兰对位点）。
/// 坐标均在臂展可达域内，由 <see cref="RobotKinematics.SolveReach"/> 精确反解抓取姿态。
/// </summary>
public static class RackLayout
{
    /// <summary>货架列数 / 层数。</summary>
    public const int ColumnCount = 5;
    public const int LevelCount = 5;

    /// <summary>立柱中心 X（托板朝 -X 伸向机器人；外移使臂前伸抓取而非俯越货架）。</summary>
    public const double PostX = 640.0;

    /// <summary>立柱高度（mm）。</summary>
    public const double PostHeight = 760.0;

    /// <summary>列间距（沿 Y，mm）。</summary>
    public const double ColumnPitch = 110.0;

    /// <summary>层间距（沿 Z，mm）。</summary>
    public const double LevelPitch = 115.0;

    /// <summary>最下层托板面高度（mm）。</summary>
    public const double BaseLevelZ = 150.0;

    /// <summary>托板尺寸：伸出长（X）× 宽（Y）× 厚（Z），mm。</summary>
    public const double PlateLengthX = 100.0;
    public const double PlateWidthY = 90.0;
    public const double PlateThickness = 8.0;

    /// <summary>抓取点距板面高度：以法兰末端为抓取点校位（末端贴合样品顶面，中心点略高）。</summary>
    public const double GraspHoverZ = 8.0;

    /// <summary>托板中心 X（立柱 - 板厚/2 - 伸出长/2）。</summary>
    public static double PlateCenterX => PostX - 20.0 - PlateLengthX / 2.0;   // 500

    /// <summary>货架 1 列的 Y 坐标（+Y 侧；货架 2 取负）。</summary>
    public static double ColumnY(int column) => 60.0 + column * ColumnPitch;

    /// <summary>第 level 层托板面高度 Z。</summary>
    public static double LevelZ(int level) => BaseLevelZ + level * LevelPitch;

    /// <summary>单个货位定义：名称 + 法兰抓取对位点（世界系 mm）。</summary>
    public sealed record SlotPoint(string Name, double X, double Y, double Z);

    /// <summary>枚举全部货位（货架 1：A01–E05，行 A–E 对应层 1–5；货架 2：P01–P25）。</summary>
    public static IEnumerable<SlotPoint> Slots()
    {
        for (var rack = 0; rack < 2; rack++)
        {
            var sign = rack == 0 ? 1.0 : -1.0;
            for (var c = 0; c < ColumnCount; c++)
            {
                var y = ColumnY(c) * sign;
                for (var l = 0; l < LevelCount; l++)
                {
                    var name = rack == 0
                        ? $"{(char)('A' + l)}{c + 1:D2}"          // A01–E05
                        : $"P{l * ColumnCount + c + 1:D2}";       // P01–P25
                    yield return new SlotPoint(
                        name,
                        PlateCenterX,
                        y,
                        LevelZ(l) + PlateThickness / 2.0 + GraspHoverZ);
                }
            }
        }
    }
}
