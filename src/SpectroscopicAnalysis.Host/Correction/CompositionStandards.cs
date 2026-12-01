namespace SpectroscopicAnalysis.Host.Correction;

/// <summary>
/// 成分标准判定模块（生产样合格判定；判级标准对照见 docs/上位机任务清单 与 GB/T 标准对照表）：
/// 变形铝及铝合金 GB/T 3190 · 铸造铝合金 GB/T 1173 / GB/T 8733 · 纯铝（重熔用铝锭） GB/T 1196
/// （方法标准均为 GB/T 7999）。本文件录入 GB/T 1196-2023 表1（纯铝）完整限值，其余类别留扩展点。
/// </summary>
public static class CompositionStandards
{
    /// <summary>纯铝样（原铝/重熔用铝锭，GB/T 1196）在 AlloyType 中的类别前缀约定（如"纯铝"或"纯铝-Al99.70"）：以该前缀开头即按 GB/T 1196 自动定级判定。</summary>
    public const string RawAluminumAlloyPrefix = "纯铝";

    /// <summary>铸造铝合金样在 AlloyType 中的类别前缀约定（如"铸造铝-ZL104"）：以该前缀开头按 GB/T 1173 按合金代号判定。</summary>
    public const string CastingAlloyPrefix = "铸造铝";

    /// <summary>注册表单"铝锭类型"选项（生产样专用；判级标准录入情况见 CategoryStandardNames）。</summary>
    public static readonly IReadOnlyList<string> IngotCategoryOptions =
        [RawAluminumAlloyPrefix, CastingAlloyPrefix, "变形铝"];

    /// <summary>注册表单下拉选项（Code+Display 成对；用 record 而非命名元组——WPF DisplayMemberPath/SelectedValuePath
    /// 靠反射取公共属性，元组字段非属性会静默绑定失败、下拉空白）。</summary>
    public sealed record AlloyOption(string Code, string Display);

    /// <summary>铸造铝合金二级"合金代号"选项（Code+Display；ZL101H 注册显示别名 ZL101A）。</summary>
    public static readonly IReadOnlyList<AlloyOption> CastingAlloyChoices =
    [
        new AlloyOption("ZL101", "ZL101"),
        new AlloyOption("ZL101H", "ZL101H(ZL101A)"),
        new AlloyOption("AlSi7Mg", "AlSi7Mg"),
        new AlloyOption("AlSi7MgE", "AlSi7MgE"),
        new AlloyOption("AlSi10Mg", "AlSi10Mg"),
        new AlloyOption("ZL104", "ZL104"),
        new AlloyOption("ZL201", "ZL201"),
    ];

    /// <summary>纯铝牌号选项（取自 RawAluminumGrades 牌号顺序，与限值表自动同步；用属性延迟求值避免静态初始化顺序问题）。</summary>
    public static IReadOnlyList<AlloyOption> RawAluminumGradeChoices =>
        RawAluminumGrades.Select(g => new AlloyOption(g.Grade, g.Grade)).ToList();

    /// <summary>变形铝常见牌号选项（GB/T 3190 常用牌号种子清单；标准限值未录入，判级暂跳过，可按需扩充）。</summary>
    public static readonly IReadOnlyList<AlloyOption> WroughtAlloyGradeChoices =
    [
        new AlloyOption("1060", "1060"),
        new AlloyOption("1050A", "1050A"),
        new AlloyOption("1100", "1100"),
        new AlloyOption("2A12", "2A12"),
        new AlloyOption("3003", "3003"),
        new AlloyOption("3004", "3004"),
        new AlloyOption("5052", "5052"),
        new AlloyOption("5083", "5083"),
        new AlloyOption("5754", "5754"),
        new AlloyOption("6061", "6061"),
        new AlloyOption("6063", "6063"),
        new AlloyOption("6082", "6082"),
        new AlloyOption("7075", "7075"),
        new AlloyOption("8011", "8011"),
    ];

    /// <summary>按铝锭类别返回对应牌号选项（注册表单"牌号"下拉数据源；类别未匹配时返回空表）。</summary>
    public static IReadOnlyList<AlloyOption> GradeChoicesFor(string category) => category switch
    {
        var c when c == RawAluminumAlloyPrefix => RawAluminumGradeChoices,
        var c when c == CastingAlloyPrefix => CastingAlloyChoices,
        "变形铝" => WroughtAlloyGradeChoices,
        _ => Array.Empty<AlloyOption>(),
    };

    /// <summary>类别 → 判级标准号对照（GB/T 7999 方法标准之外）；限值表当前已录入纯铝与铸造铝合金。</summary>
    public static readonly IReadOnlyDictionary<string, string> CategoryStandardNames = new Dictionary<string, string>
    {
        ["变形铝"] = "GB/T 3190",
        [CastingAlloyPrefix] = "GB/T 1173 / GB/T 8733",
        [RawAluminumAlloyPrefix] = "GB/T 1196",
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

    /// <summary>主元素区间（表3）：实测按位数修约后须落在 [Min, Max] 内。</summary>
    public sealed record RangeItem(double Min, double Max, int Decimals);

    /// <summary>Fe 砂型(S)/金属型(J)双档上限（ZL101/ZL104；分析结果自动分档：≤S 记 S 类，≤J 记 J 类，超 J 不合格）。</summary>
    public sealed record FeDualLimit(LimitItem Sand, LimitItem Metal);

    /// <summary>铸造铝合金牌号限值（GB/T 1173 表3 主元素区间 + 表4 杂质上限）。</summary>
    public sealed class CastingAlloyLimits
    {
        /// <summary>合金代号（规范名）。</summary>
        public string Code { get; init; } = string.Empty;

        /// <summary>主元素区间（表3；"Al 余量"不录入——由杂质总和与区间共同约束）。</summary>
        public required IReadOnlyDictionary<string, RangeItem> MainRanges { get; init; }

        /// <summary>杂质上限（表4；"Fe"键为双档，其余为单档上限；null = 表中"—"不设限）。</summary>
        public required IReadOnlyDictionary<string, LimitItem> ImpurityLimits { get; init; }

        /// <summary>Fe 砂型(S)/金属型(J)双档（仅 ZL101/ZL104 有值；单档合金为 null）。</summary>
        public FeDualLimit? FeSJMetal { get; init; }

        /// <summary>其它杂质分量上限（表4"其它杂质 分量"）。</summary>
        public LimitItem OtherSingleLimit { get; init; } = new(0.05, 2);

        /// <summary>其它杂质总量上限（表4"其它杂质 总量"）。</summary>
        public LimitItem TotalImpurityLimit { get; init; } = new(0.15, 2);
    }

    /// <summary>ZL101 与 ZL104 共用的 Fe S/J 双档（须先于 CastingAlloys 初始化——静态字段按声明顺序执行）。</summary>
    private static readonly FeDualLimit FeSj = new(new LimitItem(0.5, 1), new LimitItem(0.9, 1));
    private static readonly FeDualLimit FeSjZl104 = new(new LimitItem(0.6, 1), new LimitItem(0.9, 1));

    /// <summary>铸造铝合金限值表（GB/T 1173 表3/表4；代号键含别名）。</summary>
    internal static readonly IReadOnlyDictionary<string, CastingAlloyLimits> CastingAlloys = BuildCastingAlloys();

    private static Dictionary<string, CastingAlloyLimits> BuildCastingAlloys()
    {
        // 主元素区间构造辅助：(元素, 下限, 上限, 修约位数)
        static IReadOnlyDictionary<string, RangeItem> Ranges(params (string Name, double Min, double Max, int Decimals)[] ranges) =>
            ranges.ToDictionary(r => r.Name, r => new RangeItem(r.Min, r.Max, r.Decimals));

        // 杂质上限构造辅助：(元素, 上限, 修约位数)，上限 null = 不设限
        static IReadOnlyDictionary<string, LimitItem> Impurities(params (string Name, double? Limit, int Decimals)[] items) =>
            items.Where(i => i.Limit is not null).ToDictionary(i => i.Name, i => new LimitItem(i.Limit!.Value, i.Decimals));

        var zl101 = new CastingAlloyLimits
        {
            Code = "ZL101",
            MainRanges = Ranges(("Si", 6.50, 7.50, 2), ("Mg", 0.25, 0.45, 2), ("Ti", 0.08, 0.20, 2)),
            ImpurityLimits = Impurities(("Fe", 0.5, 1), ("Mn", 0.35, 2), ("Zn", 0.30, 2), ("Cu", 0.20, 2)),
            FeSJMetal = FeSj,
        };
        var zl101h = new CastingAlloyLimits
        {
            Code = "ZL101H",
            MainRanges = Ranges(("Si", 6.50, 7.50, 2), ("Mg", 0.25, 0.45, 2), ("Ti", 0.08, 0.20, 2)),
            ImpurityLimits = Impurities(("Fe", 0.2, 1), ("Mn", 0.10, 2), ("Zn", 0.10, 2), ("Cu", 0.20, 2)),
        };
        var alSi7Mg = new CastingAlloyLimits
        {
            Code = "AlSi7Mg",
            MainRanges = Ranges(("Si", 6.50, 7.50, 2), ("Mg", 0.25, 0.45, 2), ("Ti", 0.08, 0.20, 2)),
            ImpurityLimits = Impurities(("Fe", 0.18, 2), ("Mn", 0.10, 2), ("Zn", 0.07, 2), ("Cu", 0.05, 2)),
            OtherSingleLimit = new LimitItem(0.03, 2),
            TotalImpurityLimit = new LimitItem(0.10, 2),
        };
        var alSi7MgE = new CastingAlloyLimits
        {
            Code = "AlSi7MgE",
            MainRanges = Ranges(("Si", 7.0, 7.5, 1), ("Mg", 0.3, 0.4, 1)),
            ImpurityLimits = Impurities(("Fe", 0.15, 2), ("Mn", 0.015, 3), ("Zn", 0.07, 2), ("Cu", 0.01, 2), ("Ti", 0.01, 2)),
            OtherSingleLimit = new LimitItem(0.01, 2),
            TotalImpurityLimit = new LimitItem(0.03, 2),
        };
        var alSi10Mg = new CastingAlloyLimits
        {
            Code = "AlSi10Mg",
            MainRanges = Ranges(("Si", 9.00, 11.00, 2), ("Mg", 0.20, 0.50, 2), ("Mn", 0.001, 0.40, 3)),
            ImpurityLimits = Impurities(("Fe", 0.50, 2), ("Zn", 0.10, 2), ("Cu", 0.05, 2), ("Ti", 0.15, 2)),
        };
        var zl104 = new CastingAlloyLimits
        {
            Code = "ZL104",
            MainRanges = Ranges(("Si", 8.00, 10.50, 2), ("Mg", 0.17, 0.35, 2), ("Mn", 0.2, 0.5, 1)),
            ImpurityLimits = Impurities(("Fe", 0.6, 1), ("Zn", 0.25, 2), ("Cu", 0.1, 1)),
            FeSJMetal = FeSjZl104,
        };
        var zl201 = new CastingAlloyLimits
        {
            Code = "ZL201",
            MainRanges = Ranges(("Ti", 0.15, 0.35, 2), ("Mn", 0.6, 1.0, 1), ("Cu", 4.5, 5.3, 1)),
            ImpurityLimits = Impurities(("Fe", 0.25, 2), ("Zn", 0.2, 1), ("Mg", 0.05, 2), ("Si", 0.3, 1)),
        };

        // 代号键（含别名 ZL101A → ZL101H）
        return new Dictionary<string, CastingAlloyLimits>
        {
            ["ZL101"] = zl101,
            ["ZL101H"] = zl101h,
            ["ZL101A"] = zl101h,
            ["AlSi7Mg"] = alSi7Mg,
            ["AlSi7MgE"] = alSi7MgE,
            ["AlSi10Mg"] = alSi10Mg,
            ["ZL104"] = zl104,
            ["ZL201"] = zl201,
        };
    }

    /// <summary>
    /// 从 AlloyType 解析铸造铝合金代号（约定"铸造铝-代号"或"铸造铝代号"；忽略大小写，支持 ZL101A 别名）。
    /// 解析成功返回 true 与规范代号；非铸造铝样或代号无法识别返回 false。
    /// </summary>
    public static bool TryParseCastingAlloyCode(string? alloyType, out string code)
    {
        code = string.Empty;
        if (alloyType is null || !alloyType.StartsWith(CastingAlloyPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var rest = alloyType[CastingAlloyPrefix.Length..].TrimStart('-', '－', ' ');
        if (rest.Length == 0)
        {
            return false;
        }

        foreach (var key in CastingAlloys.Keys)
        {
            if (string.Equals(rest, key, StringComparison.OrdinalIgnoreCase))
            {
                code = CastingAlloys[key].Code;   // 规范代号（别名归一）
                return true;
            }
        }

        return false;
    }
}

/// <summary>铸造铝合金判定结果：IsPass=是否合格；AlloyCode=判定所用合金代号；FeClass=达成的 Fe 档别（S/J，仅双档合金且有值时）；FailedItems=超限项描述。</summary>
public sealed record CastingEvaluation(bool IsPass, string AlloyCode, string? FeClass, IReadOnlyList<string> FailedItems);

/// <summary>纯铝判定结果：IsPass=是否合格；Grade=自动定级牌号（不合格为 null）；FailedItems=最高纯度牌号口径下的超限项描述。</summary>
public sealed record RawAluminumEvaluation(bool IsPass, string? Grade, IReadOnlyList<string> FailedItems, double TotalImpurity);

/// <summary>纯铝成分标准判定器（GB/T 1196-2023 表1 + GB/T 8170 修约比较；自动定级：纯度从高到低首个全部达标牌号）。</summary>
public static class CompositionStandardEvaluator
{
    /// <summary>纯度从高到低的定级检查顺序（E 系紧随同纯度普通牌号）。</summary>
    private static readonly IReadOnlyList<CompositionStandards.GradeLimits> OrderedGrades =
        CompositionStandards.RawAluminumGrades;

    /// <summary>
    /// 纯铝自动定级判定：逐牌号检查各元素上限、其他单个上限、杂质总和上限与 Al 最低含量，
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

    /// <summary>
    /// 铸造铝合金判定（GB/T 1173 表3 主元素区间 + 表4 杂质上限）：
    /// 主元素按区间下/上限修约比较；杂质按上限判（Fe 双档合金由分析结果自动分档：≤S 记 S 类、≤J 记 J 类、超 J 不合格）；
    /// 未列入两表的元素按其它杂质分量判；杂质总和按总量限判。失败明细按该合金口径列出。
    /// </summary>
    public static CastingEvaluation EvaluateCastingAlloy(string code, IReadOnlyDictionary<string, double> concentrations)
    {
        var limits = CompositionStandards.CastingAlloys.FirstOrDefault(kv => kv.Value.Code == code).Value
                     ?? throw new ArgumentException($"未知铸造铝合金代号：{code}", nameof(code));
        var failed = new List<string>();
        string? feClass = null;

        // 主元素区间（表3）
        foreach (var (element, range) in limits.MainRanges)
        {
            if (!concentrations.TryGetValue(element, out var value))
            {
                failed.Add($"{element} 未检出（主元素区间 {range.Min:0.##}~{range.Max:0.##}%，{code}）");
                continue;
            }

            var rounded = CompositionStandards.RoundHalfEven(value, range.Decimals);
            if (rounded < range.Min || rounded > range.Max)
            {
                failed.Add($"{element} {value:0.###}% 超出主元素区间 {range.Min:0.##}~{range.Max:0.##}%（{code}）");
            }
        }

        // 杂质上限（表4）；Fe 双档合金由分析结果自动分档
        foreach (var (element, limit) in limits.ImpurityLimits)
        {
            if (!concentrations.TryGetValue(element, out var value))
            {
                continue;
            }

            if (element == "Fe" && limits.FeSJMetal is not null)
            {
                var sj = limits.FeSJMetal;
                if (CompositionStandards.MeetsLimit(value, sj.Sand))
                {
                    feClass = "S";   // 满足砂型档（更严）
                }
                else if (CompositionStandards.MeetsLimit(value, sj.Metal))
                {
                    feClass = "J";   // 不满足 S 档但满足金属型档
                }
                else
                {
                    failed.Add($"Fe {value:0.###}% 超 S/J 双档上限 {sj.Sand.Limit:0.##}/{sj.Metal.Limit:0.##}%（{code}）");
                }

                continue;
            }

            if (!CompositionStandards.MeetsLimit(value, limit))
            {
                failed.Add($"{element} {value:0.###}% 超杂质上限 {limit.Limit:0.###}%（{code}）");
            }
        }

        // 其它杂质分量：未列入主元素表与杂质表的元素
        foreach (var (element, value) in concentrations)
        {
            if (limits.MainRanges.ContainsKey(element) || limits.ImpurityLimits.ContainsKey(element))
            {
                continue;
            }

            if (!CompositionStandards.MeetsLimit(value, limits.OtherSingleLimit))
            {
                failed.Add($"{element} {value:0.###}% 超其它杂质分量上限 {limits.OtherSingleLimit.Limit:0.###}%（{code}）");
            }
        }

        // 其它杂质总量：仅统计未列入该合金成分表（主元素区间/杂质表）的元素——主元素不计入"其它杂质"
        var total = CompositionStandards.RoundHalfEven(
            concentrations.Where(kv => kv.Key != "Al"
                                      && !limits.MainRanges.ContainsKey(kv.Key)
                                      && !limits.ImpurityLimits.ContainsKey(kv.Key)).Sum(kv => kv.Value),
            limits.TotalImpurityLimit.Decimals);
        if (total > limits.TotalImpurityLimit.Limit)
        {
            failed.Add($"其它杂质总量 {total:0.###}% 超上限 {limits.TotalImpurityLimit.Limit:0.###}%（{code}）");
        }

        return new CastingEvaluation(failed.Count == 0, code, feClass, failed);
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
