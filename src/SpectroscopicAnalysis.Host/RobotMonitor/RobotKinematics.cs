namespace SpectroscopicAnalysis.Host.RobotMonitor;

/// <summary>
/// 机器人运动学（纯 C#，xUnit 可测，与 tools/robot-assets/fk_tool.py / rig.json 同一套模型）：
/// 法兰盘正解 FK + 工作姿态反解 IK。
/// 模型：关节绕装配位姿世界系固定轴旋转（J1→J6 依次作用于法兰原点），单位 mm / 度。
/// 该简化模型中 J2/J3/J5 均绕 Y 轴旋转（不改变 Y 坐标），Y 恒等于 530.5·sin(J1)，
/// 位置有效自由度为 2（X + Z），J1 由 Y 反解、(X,Z) 由 J2/J3/J5 增广最小二乘精确拟合。
/// 用途：工位 Work/Transit 姿态由标记坐标精确反解（替代 fk_tool.py 网格搜索取整值），
/// 保证 3D 法兰盘数学上精确落在工位标记点位（误差 < 0.001mm）。
/// </summary>
public static class RobotKinematics
{
    /// <summary>装配位姿（全零关节角）下的法兰盘中心（wrist_disk 中心，世界系 mm）。</summary>
    private static readonly double[] FlangeHome = [530.5, 0.0, 889.1];

    /// <summary>关节轴定义：pivot 为装配位姿世界系转轴过点，direction 为转轴方向（与 rig.json 一致）。</summary>
    private static readonly (double[] Pivot, double[] Axis)[] Joints =
    [
        ([0.0, 0.0, 0.0], [0.0, 0.0, 1.0]),     // J1（基座回转，Z 轴）
        ([61.5, 0.0, 230.0], [0.0, 1.0, 0.0]),  // J2（大臂俯仰，Y 轴）
        ([10.0, 0.0, 470.0], [0.0, 1.0, 0.0]),  // J3（小臂俯仰，Y 轴）
        ([288.0, 0.0, 889.0], [1.0, 0.0, 0.0]), // J4（腕回转，X 轴）
        ([500.0, 0.0, 889.0], [0.0, 1.0, 0.0]), // J5（腕俯仰，Y 轴）
        ([528.0, 0.0, 889.0], [1.0, 0.0, 0.0]), // J6（法兰回转，X 轴）
    ];

    /// <summary>法兰落点（世界系 mm）：按 J1→J6 顺序依次绕各自固定轴旋转装配位姿法兰点。</summary>
    public static (double X, double Y, double Z) FlangePosition(in RobotPose pose)
    {
        var p = (double[])FlangeHome.Clone();
        for (var i = 0; i < 6; i++)
        {
            var ang = pose[i];
            if (ang == 0)
            {
                continue;
            }

            Rotate(ref p, ang, Joints[i].Pivot, Joints[i].Axis);
        }

        return (p[0], p[1], p[2]);
    }

    /// <summary>
    /// 工作姿态反解：J4=J6=0，Gauss-Newton 增广最小二乘解 J2/J3/J5 使法兰精确落在 (x,y,z)，
    /// 正则项把解拉向 seed（锁定肘部构型分支，姿态自然）。
    /// 模型约束：J2/J3/J5 绕 Y 轴旋转不改变 Y 坐标，Y 恒等于 FlangeHome.Y 平面回转结果
    /// （装配位姿法兰在 +X 轴上，即 Y = 530.5·sin(J1)），故 J1 由 asin(y/530.5) 确定，
    /// 在两分支（j1 / π−j1）中取距 seed.J1 最近者；剩余 (x,z) 由 J2/J3/J5 精确拟合。
    /// 未收敛（含目标超出可达域）返回 null，调用方记录日志回退。
    /// </summary>
    public static RobotPose? SolveReach(double x, double y, double z, in RobotPose seed)
    {
        // J1 分支选择：Y 坐标只由 J1 决定，|y| > 法兰回转半径时不可达
        const double flangeHomeX = 530.5;
        if (Math.Abs(y) > flangeHomeX)
        {
            return null;
        }

        var j1Base = Math.Asin(y / flangeHomeX) * 180.0 / Math.PI;
        var j1 = Math.Abs(NormalizeAngle(j1Base) - NormalizeAngle(seed.J1))
            <= Math.Abs(NormalizeAngle(180.0 - j1Base) - NormalizeAngle(seed.J1))
                ? NormalizeAngle(j1Base)
                : NormalizeAngle(180.0 - j1Base);
        var q = new[] { seed.J2, seed.J3, seed.J5 };
        var seedQ = new[] { seed.J2, seed.J3, seed.J5 };

        // 残差 5 行：[X 误差, Z 误差, 三轴正则项]；位置权重 1，正则权重弱（仅定分支、不碍精度）
        double[] Residual(double[] qi, double wAngle)
        {
            var (fx, _, fz) = FlangePosition(new RobotPose(j1, qi[0], qi[1], 0.0, qi[2], 0.0));
            return
            [
                fx - x,
                fz - z,
                wAngle * (qi[0] - seedQ[0]),
                wAngle * (qi[1] - seedQ[1]),
                wAngle * (qi[2] - seedQ[2]),
            ];
        }

        // 阶段一（带正则，稳定收敛到 seed 附近构型）；阶段二（无正则，抛光到位置残差 ~0）
        bool Iterate(double wAngle, double positionTolMm, int maxIter)
        {
            for (var iter = 0; iter < maxIter; iter++)
            {
                var r = Residual(q, wAngle);
                if (Math.Abs(r[0]) < positionTolMm && Math.Abs(r[1]) < positionTolMm)
                {
                    return true;
                }

                // 数值雅可比（前向差分，步长 1e-4 度）：5 行 × 3 列
                const double h = 1e-4;
                var jt = new double[5, 3];
                for (var c = 0; c < 3; c++)
                {
                    var qp = (double[])q.Clone();
                    qp[c] += h;
                    var rp = Residual(qp, wAngle);
                    for (var k = 0; k < 5; k++)
                    {
                        jt[k, c] = (rp[k] - r[k]) / h;
                    }
                }

                // 解 (JᵀJ + λI) dq = Jᵀ r，q ← q − dq
                var jtj = new double[3, 3];
                var jtr = new double[3];
                for (var i = 0; i < 5; i++)
                {
                    for (var c = 0; c < 3; c++)
                    {
                        jtr[c] += jt[i, c] * r[i];
                        for (var k = 0; k < 3; k++)
                        {
                            jtj[c, k] += jt[i, c] * jt[i, k];
                        }
                    }
                }

                var dq = SolveLinearSystem(jtj, jtr, lambda: 1e-8);
                if (dq is null || Norm3(dq) > 180.0)
                {
                    return false; // 奇异/发散：放弃本分支
                }

                for (var k = 0; k < 3; k++)
                {
                    q[k] -= dq[k];
                }
            }

            var final = Residual(q, wAngle);
            return Math.Abs(final[0]) < positionTolMm && Math.Abs(final[1]) < positionTolMm;
        }

        return Iterate(0.01, 5e-3, 60) && Iterate(0.0, 1e-6, 20)
            ? new RobotPose(NormalizeAngle(j1), q[0], q[1], 0.0, q[2], 0.0)
            : null;
    }

    /// <summary>绕过 pivot 的 axis 旋转点 p（Rodrigues 公式，与 fk_tool.py rotation_matrix 一致）。</summary>
    private static void Rotate(ref double[] p, double angleDeg, double[] pivot, double[] axis)
    {
        var len = Math.Sqrt(axis[0] * axis[0] + axis[1] * axis[1] + axis[2] * axis[2]);
        var (ux, uy, uz) = (axis[0] / len, axis[1] / len, axis[2] / len);
        var a = angleDeg * Math.PI / 180.0;
        var (c, s) = (Math.Cos(a), Math.Sin(a));

        // 平移到转轴坐标系：v = p - pivot
        var (vx, vy, vz) = (p[0] - pivot[0], p[1] - pivot[1], p[2] - pivot[2]);
        // Rodrigues：v' = c*v + s*(u×v) + (1-c)*(u·v)*u
        var dot = ux * vx + uy * vy + uz * vz;
        var cx = uy * vz - uz * vy;
        var cy = uz * vx - ux * vz;
        var cz = ux * vy - uy * vx;
        p[0] = pivot[0] + c * vx + s * cx + (1 - c) * dot * ux;
        p[1] = pivot[1] + c * vy + s * cy + (1 - c) * dot * uy;
        p[2] = pivot[2] + c * vz + s * cz + (1 - c) * dot * uz;
    }

    /// <summary>3 维向量模长。</summary>
    private static double Norm3(double[] v) => Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);

    /// <summary>带 Tikhonov 阻尼的 3×3 线性方程组求解（高斯消元，奇异返回 null）。</summary>
    private static double[]? SolveLinearSystem(double[,] a, double[] b, double lambda)
    {
        const int n = 3;
        var m = new double[n, n + 1];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                m[i, j] = a[i, j] + (i == j ? lambda : 0.0);
            }

            m[i, n] = b[i];
        }

        for (var col = 0; col < n; col++)
        {
            var piv = col;
            for (var r = col + 1; r < n; r++)
            {
                if (Math.Abs(m[r, col]) > Math.Abs(m[piv, col]))
                {
                    piv = r;
                }
            }

            if (Math.Abs(m[piv, col]) < 1e-12)
            {
                return null;
            }

            for (var j = 0; j <= n; j++)
            {
                (m[col, j], m[piv, j]) = (m[piv, j], m[col, j]);
            }

            for (var r = 0; r < n; r++)
            {
                if (r == col)
                {
                    continue;
                }

                var f = m[r, col] / m[col, col];
                for (var j = col; j <= n; j++)
                {
                    m[r, j] -= f * m[col, j];
                }
            }
        }

        var x = new double[n];
        for (var i = 0; i < n; i++)
        {
            x[i] = m[i, n] / m[i, i];
        }

        return x;
    }

    /// <summary>角度归一到 (−180, 180]，避免方位角超出主值区间。</summary>
    private static double NormalizeAngle(double deg)
    {
        var a = deg % 360.0;
        if (a > 180.0)
        {
            a -= 360.0;
        }

        return a;
    }
}
