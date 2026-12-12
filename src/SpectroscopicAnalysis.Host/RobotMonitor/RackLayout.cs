namespace SpectroscopicAnalysis.Host.RobotMonitor;

/// <summary>
/// 货架布局定义（3D 示意与抓取点位共用，装配位姿世界系 mm）：
/// 两排货架各 5 列 × 5 层，列沿方位角弧形排列（回转半径恒定，保证全部货位在臂展可达域内），
/// 货架 1（A01–E05）在 +Y 侧、货架 2（P01–P25）在 -Y 侧，托臂朝向机器人（-X，随列方位角旋转）。
/// 抓取点位 = 托架底板中心上方（法兰对位点）。
/// </summary>
public static class RackLayout
{
    /// <summary>货架列数 / 层数。</summary>
    public const int ColumnCount = 5;
    public const int LevelCount = 5;

    /// <summary>货架列立柱中心回转半径（围绕机器人基座的弧形排列）。</summary>
    public const double PostRadius = 520.0;

    /// <summary>托架中心相对立柱的径向内偏移（托臂伸向机器人）。</summary>
    public const double BracketOffset = 45.0;

    /// <summary>最下层托架板面高度 / 层间距。</summary>
    public const double BaseLevelZ = 150.0;
    public const double LevelPitch = 115.0;

    /// <summary>货架 1 各列方位角（度，+Y 侧）；货架 2 取负。</summary>
    public static readonly double[] ColumnAzimuths = [34.0, 44.0, 54.0, 64.0, 74.0];

    /// <summary>托架板厚（抓取点在其上方）。</summary>
    public const double PlateThickness = 8.0;

    /// <summary>抓取点距板面高度（法兰对位略高于托架板，抓取语义停留位）。</summary>
    public const double GraspHoverZ = 15.0;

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
                var az = ColumnAzimuths[c] * sign * Math.PI / 180.0;
                for (var l = 0; l < LevelCount; l++)
                {
                    // 抓取点半径 = 立柱半径 - 托臂偏移，高度 = 板面 + 抓取悬停
                    var radius = PostRadius - BracketOffset;
                    var x = radius * Math.Cos(az);
                    var y = radius * Math.Sin(az);
                    var z = BaseLevelZ + l * LevelPitch + PlateThickness + GraspHoverZ;
                    var name = rack == 0
                        ? $"{(char)('A' + l)}{c + 1:D2}"          // A01–E05
                        : $"P{l * ColumnCount + c + 1:D2}";       // P01–P25
                    yield return new SlotPoint(name, x, y, z);
                }
            }
        }
    }
}
