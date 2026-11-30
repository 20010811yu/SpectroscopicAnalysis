namespace SpectroscopicAnalysis.Host.Correction;

/// <summary>
/// 成分标准判定模块（生产样合格判定；判级标准对照见 docs/上位机任务清单 与 GB/T 标准对照表）：
/// 变形铝及铝合金 GB/T 3190 · 铸造铝合金 GB/T 1173 / GB/T 8733 · 原铝/重熔用铝锭 GB/T 1196 · 压铸铝合金 GB/T 15115
/// （方法标准均为 GB/T 7999）。本文件录入 GB/T 1196-2023 表1（原铝）完整限值，其余类别留扩展点。
/// </summary>
public static class CompositionStandards
{
    /// <summary>原铝样在 AlloyType 中的类别前缀约定（如"原铝"或"原铝-Al99.70"）：以该前缀开头即按 GB/T 1196 自动定级判定。</summary>
    public const string RawAluminumAlloyPrefix = "原铝";

    /// <summary>类别 → 判级标准号对照（GB/T 7999 方法标准之外）；限值表当前仅录入原铝。</summary>
    public static readonly IReadOnlyDictionary<string, string> CategoryStandardNames = new Dictionary<string, string>
    {
        ["变形铝"] = "GB/T 3190",
        ["铸造铝"] = "GB/T 1173 / GB/T 8733",
        [RawAluminumAlloyPrefix] = "GB/T 1196",
        ["压铸铝"] = "GB/T 15115",
    };

    /// <summary>牌号限值项：上限值与修约位数（修约比较法 GB/T 8170，修约位数与标准表列位数一致）。</summary>
    public sealed record LimitItem(double Limit, int Decimals);

    /// <summary>单个牌号的化学成分限值（质量分数 %）：Al 不小于 MinAl；元素上限 null = 该元素不设限（标准表中"—"）。</summary>
    public sealed record GradeLimits(
        string Grade,
        double MinAl,
        IReadOnlyDictionary<string, LimitItem> ElementLimits,
        LimitItem OtherSingleLimit,
        LimitItem TotalImpurityLimit);

    /// <summary>GB/T 1196-2023 表1 牌号顺序（定级按此序：纯度从高到低，E 系牌号紧随同纯度普通牌号之后）。</summary>
    internal static readonly IReadOnlyList<GradeLimits> RawAluminumGrades =
    [
        Grade("Al99.85", 99.85, ("Si", 0.08, 2), ("Fe", 0.12, 2), ("Cu", 0.005, 3), ("Ga", 0.03, 2),
            ("Mg", 0.02, 2), ("Zn", 0.025, 3), null, ("V", 0.02, 2), ("Ti", 0.02, 2), 0.015, 3, 0.15, 2),
        Grade("Al99.80", 99.80, ("Si", 0.09, 2), ("Fe", 0.14, 2), ("Cu", 0.005, 3), ("Ga", 0.03, 2),
            ("Mg", 0.02, 2), ("Zn", 0.03, 2), null, ("V", 0.03, 2), ("Ti", 0.02, 2), 0.015, 3, 0.20, 2),
        Grade("Al99.70", 99.70, ("Si", 0.10, 2), ("Fe", 0.20, 2), ("Cu", 0.007, 3), ("Ga", 0.03, 2),
            ("Mg", 0.02, 2), ("Zn", 0.03, 2), null, ("V", 0.03, 2), ("Ti", 0.02, 2), 0.03, 2, 0.30, 2),
        Grade("Al99.60", 99.60, ("Si", 0.16, 2), ("Fe", 0.25, 2), ("Cu", 0.01, 2), ("Ga", 0.03, 2),
            ("Mg", 0.03, 2), ("Zn", 0.03, 2), null, ("V", 0.03, 2), ("Ti", 0.03, 2), 0.03, 2, 0.40, 2),
        Grade("Al99.50", 99.50, ("Si", 0.22, 2), ("Fe", 0.30, 2), ("Cu", 0.02, 2), ("Ga", 0.03, 2),
            ("Mg", 0.05, 2), ("Zn", 0.05, 2), null, ("V", 0.03, 2), ("Ti", 0.03, 2), 0.03, 2, 0.50, 2),
        Grade("Al99.00", 99.00, ("Si", 0.42, 2), ("Fe", 0.50, 2), ("Cu", 0.02, 2), ("Ga", 0.05, 2),
            ("Mg", 0.05, 2), ("Zn", 0.05, 2), null, ("V", 0.03, 2), ("Ti", 0.03, 2), 0.05, 2, 1.00, 2),
        Grade("Al99.7E", 99.70, ("Si", 0.07, 2), ("Fe", 0.20, 2), ("Cu", 0.01, 2), null,
            ("Mg", 0.02, 2), ("Zn", 0.04, 2), ("Mn", 0.005, 3), null, null, 0.03, 2, 0.30, 2),
        Grade("Al99.6E", 99.60, ("Si", 0.10, 2), ("Fe", 0.30, 2), ("Cu", 0.01, 2), null,
            ("Mg", 0.02, 2), ("Zn", 0.04, 2), ("Mn", 0.007, 3), null, null, 0.03, 2, 0.40, 2),
    ];

    /// <summary>牌号限值构造辅助（元素序列：(名称, 上限, 修约位数)；上限 null = 标准表"—"不设限）。</summary>
    private static GradeLimits Grade(
        string grade, double minAl,
        (string, double, int) si, (string, double, int) fe, (string, double, int) cu, (string, double, int)? ga,
        (string, double, int) mg, (string, double, int) zn, (string, double, int)? mn,
        (string, double, int)? v, (string, double, int)? ti,
        double otherSingle, int otherSingleDecimals, double total, int totalDecimals)
    {
        var dict = new Dictionary<string, LimitItem>();
        foreach (var (name, limit, decimals) in new[] { si, fe, cu, mg, zn }.Concat(
                     new (string, double, int)?[] { ga, mn, v, ti }.Where(x => x is not null).Select(x => x!.Value)))
        {
            dict[name] = new LimitItem(limit, decimals);
        }

        return new GradeLimits(grade, minAl, dict,
            new LimitItem(otherSingle, otherSingleDecimals), new LimitItem(total, totalDecimals));
    }

    /// <summary>GB/T 8170 修约比较（四舍六入五成双）：按限值位数修约后再与限值比较，不大于限值即达标。</summary>
    public static bool MeetsLimit(double measured, LimitItem limit) =>
        RoundHalfEven(measured, limit.Decimals) <= limit.Limit;

    /// <summary>GB/T 8170 修约：四舍六入五成双（恰好 5 时向最近偶数修约）；用十进制字符串截断法避免二进制浮点误差。</summary>
    public static double RoundHalfEven(double value, int decimals)
    {
        var scaled = value * Math.Pow(10, decimals);
        var floor = Math.Floor(scaled);
        var fraction = scaled - floor;
        // 十进制字面量比较（消除 0.5 附近的浮点噪声）：按 1e-9 容差判断恰为 0.5
        long rounded;
        if (Math.Abs(fraction - 0.5) < 1e-9)
        {
            rounded = (long)floor % 2 == 0 ? (long)floor : (long)floor + 1;
        }
        else
        {
            rounded = (long)Math.Round(scaled, MidpointRounding.ToEven);
        }

        return rounded / Math.Pow(10, decimals);
    }
}

/// <summary>原铝判定结果：IsPass=是否合格；Grade=自动定级牌号（不合格为 null）；FailedItems=最高纯度牌号口径下的超限项描述。</summary>
public sealed record RawAluminumEvaluation(bool IsPass, string? Grade, IReadOnlyList<string> FailedItems, double TotalImpurity);

/// <summary>原铝成分标准判定器（GB/T 1196-2023 表1 + GB/T 8170 修约比较；自动定级：纯度从高到低首个全部达标牌号）。</summary>
public static class CompositionStandardEvaluator
{
    /// <summary>纯度从高到低的定级检查顺序（E 系紧随同纯度普通牌号）。</summary>
    private static readonly IReadOnlyList<CompositionStandards.GradeLimits> OrderedGrades =
        CompositionStandards.RawAluminumGrades;

    /// <summary>
    /// 原铝自动定级判定：逐牌号检查各元素上限、其他单个上限、杂质总和上限与 Al 最低含量，
    /// 首个全部达标的牌号即为定级；全部不达标 → IsPass=false，FailedItems 列出最宽松牌号口径下的超限项。
    /// concentrations：元素 → 质量分数（%）；"Al" 键可省略（按 100% − 杂质总和推算）。
    /// </summary>
    public static RawAluminumEvaluation EvaluateRawAluminum(IReadOnlyDictionary<string, double> concentrations)
    {
        foreach (var grade in OrderedGrades)
        {
            var failed = EvaluateGrade(concentrations, grade);
            if (failed.Count == 0)
            {
                return new RawAluminumEvaluation(true, grade.Grade, Array.Empty<string>(), TotalImpurity(concentrations));
            }
        }

        // 全部牌号不达标：按最宽松牌号（列表末位）口径给出超限项，便于定位原因
        var widest = OrderedGrades[^1];
        return new RawAluminumEvaluation(false, null, EvaluateGrade(concentrations, widest), TotalImpurity(concentrations));
    }

    /// <summary>单牌号检查：返回超限项描述（空列表 = 全部达标）。</summary>
    private static List<string> EvaluateGrade(IReadOnlyDictionary<string, double> c, CompositionStandards.GradeLimits grade)
    {
        var failed = new List<string>();

        // 杂质总和按表注 a 口径先修约至总和限位数（0.0X%）再参与判定与 Al 推算，避免浮点和噪声误判
        var total = CompositionStandards.RoundHalfEven(TotalImpurity(c), grade.TotalImpurityLimit.Decimals);

        // Al 最低含量（表注 a 口径：100% − 修约后杂质总和；实测含 Al 键时以实测为准）
        var al = c.TryGetValue("Al", out var measuredAl) ? measuredAl : 100 - total;
        if (al < grade.MinAl)
        {
            failed.Add($"Al {al:0.###}% 低于牌号下限 {grade.MinAl:0.00}%");
        }

        // 牌号元素表上限
        foreach (var (element, limit) in grade.ElementLimits)
        {
            if (c.TryGetValue(element, out var value) && !CompositionStandards.MeetsLimit(value, limit))
            {
                failed.Add($"{element} {value:0.###}% 超上限 {limit.Limit:0.###}%（{grade.Grade}）");
            }
        }

        // 其他单个：未列入牌号元素表的元素按其他单个上限判定
        foreach (var (element, value) in c)
        {
            if (element == "Al" || grade.ElementLimits.ContainsKey(element))
            {
                continue;
            }

            if (!CompositionStandards.MeetsLimit(value, grade.OtherSingleLimit))
            {
                failed.Add($"{element} {value:0.###}% 超其他单个上限 {grade.OtherSingleLimit.Limit:0.###}%（{grade.Grade}）");
            }
        }

        // 杂质总和（修约后比较）
        if (total > grade.TotalImpurityLimit.Limit)
        {
            failed.Add($"杂质总和 {total:0.###}% 超上限 {grade.TotalImpurityLimit.Limit:0.###}%（{grade.Grade}）");
        }

        return failed;
    }

    /// <summary>杂质总和 = 浓度表中除 Al 外全部实测值之和。</summary>
    private static double TotalImpurity(IReadOnlyDictionary<string, double> c) =>
        c.Where(kv => kv.Key != "Al").Sum(kv => kv.Value);
}
