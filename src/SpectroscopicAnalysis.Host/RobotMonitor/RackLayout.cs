namespace SpectroscopicAnalysis.Host.RobotMonitor;

/// <summary>
/// 货架布局定义（3D 示意与抓取点位共用，装配位姿世界系 mm，参照设备实照侧面/正面图）。
/// 两货架分置两处，避免同侧重叠导致手臂穿模：
/// 货架 2（P01–P25）在机器人【正前方】（+X，列沿 Y 对称展开，抓取点 x=570）；
/// 货架 1（A01–E05）在机器人【右侧】（-Y，由正前方布局绕 Z 旋转 -90° 后平移 (+320,+140) 得到，
/// 列沿 X 展开、抓取点 y=-430）。均为垂直立柱 + 水平悬臂托板 + 外端 U 形挡块，托板朝向机器人。
/// 抓取点位 = 托板中心上方（法兰末端贴合样品），由 <see cref="RobotKinematics.SolveReach"/> 精确反解。
/// </summary>
public static class RackLayout
{
    /// <summary>货架列数 / 层数。</summary>
    public const int ColumnCount = 5;
    public const int LevelCount = 5;

    /// <summary>标准朝向（正前方布局）立柱中心 X（托板朝 -X 伸向机器人；加大与基座距离，手臂前伸抓取）。</summary>
    public const double PostX = 720.0;

    /// <summary>立柱高度（mm）。</summary>
    public const double PostHeight = 760.0;

    /// <summary>列间距（沿列方向，mm）。</summary>
    public const double ColumnPitch = 110.0;

    /// <summary>层间距（沿 Z，mm）。</summary>
    public const double LevelPitch = 115.0;

    /// <summary>最下层托板面高度（mm）。</summary>
    public const double BaseLevelZ = 150.0;

    /// <summary>托板尺寸：伸出长 × 宽 × 厚，mm。</summary>
    public const double PlateLengthX = 100.0;
    public const double PlateWidthY = 90.0;
    public const double PlateThickness = 8.0;

    /// <summary>抓取点距板面高度：以法兰末端为抓取点校位（末端贴合样品顶面）。</summary>
    public const double GraspHoverZ = 8.0;

    /// <summary>U 形挡块尺寸：厚（X）× 宽（Y）× 高（Z），立沿在托板外端，样品立插槽内。</summary>
    public const double BlockThicknessX = 36.0;
    public const double BlockHeightZ = 55.0;

    /// <summary>U 形挡块中心 X（托板外端内收 20mm，与视口渲染一致）。</summary>
    public static double BlockCenterX => PlateCenterX - PlateLengthX / 2.0 + BlockThicknessX / 2.0;   // 540

    /// <summary>标准朝向托板中心 X（立柱 - 板厚/2 - 伸出长/2）。</summary>
    public static double PlateCenterX => PostX - 20.0 - PlateLengthX / 2.0;   // 570

    /// <summary>标准朝向（正前方）列的 Y 坐标：沿 Y 对称展开 -220…+220。</summary>
    public static double ColumnY(int column) => -220.0 + column * ColumnPitch;

    /// <summary>第 level 层托板面高度 Z。</summary>
    public static double LevelZ(int level) => BaseLevelZ + level * LevelPitch;

    /// <summary>单个货位定义：名称 + 法兰抓取对位点（U 形挡块上方，世界系 mm）+ 预接近点（水平插入路径起点）。</summary>
    public sealed record SlotPoint(string Name, double X, double Y, double Z, double PreX, double PreY, double PreZ);

    /// <summary>货架 1（右侧）位姿变换参数：绕 Z 旋转 -90° 后平移（与 3D 渲染共用，保证点位与模型一致）。</summary>
    public const double RightRackRotateDeg = -90.0;
    public const double RightRackTranslateX = 320.0;
    public const double RightRackTranslateY = 200.0;

    /// <summary>把正前方布局坐标变换到货架 1（右侧）位置：绕原点旋转 -90°，再平移。</summary>
    public static (double X, double Y) ToRightRack(double x, double y)
    {
        var rad = RightRackRotateDeg * Math.PI / 180.0;
        var rx = x * Math.Cos(rad) - y * Math.Sin(rad);
        var ry = x * Math.Sin(rad) + y * Math.Cos(rad);
        return (rx + RightRackTranslateX, ry + RightRackTranslateY);
    }

    /// <summary>枚举全部货位（货架 1：A01–E05 右侧；货架 2：P01–P25 正前方）。</summary>
    public static IEnumerable<SlotPoint> Slots()
    {
        for (var rack = 0; rack < 2; rack++)
        {
            for (var c = 0; c < ColumnCount; c++)
            {
                var cy = ColumnY(c);
                for (var l = 0; l < LevelCount; l++)
                {
                    // 抓取点 = U 形挡块顶面上方（样品立插 U 槽，法兰末端贴合样品顶）
                    var gz = LevelZ(l) + PlateThickness / 2.0 + BlockHeightZ + GraspHoverZ;
                    var name = rack == 0
                        ? $"{(char)('A' + l)}{c + 1:D2}"          // A01–E05（右侧）
                        : $"P{l * ColumnCount + c + 1:D2}";       // P01–P25（正前方）
                    // 抓取点/预接近点 = 标准朝向 (540, cy)（U 块）与其外侧 100mm/上方 30mm，货架 1 经右侧位姿变换
                    var (gx, gy) = rack == 0 ? ToRightRack(BlockCenterX, cy) : (BlockCenterX, cy);
                    var (px, py) = rack == 0 ? ToRightRack(BlockCenterX + 100.0, cy) : (BlockCenterX + 100.0, cy);
                    yield return new SlotPoint(name, gx, gy, gz, px, py, gz + 30.0);
                }
            }
        }
    }
}
