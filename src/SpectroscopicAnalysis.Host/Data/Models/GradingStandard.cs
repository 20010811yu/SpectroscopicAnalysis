namespace SpectroscopicAnalysis.Host.Data.Models;

/// <summary>单个元素的标准限值规格（下限/上限均可空，双空表示不设限；Decimals 为 GB/T 8170 修约小数位数）。</summary>
public sealed record ElementStandardSpec(double? Min, double? Max, int Decimals = 2);

/// <summary>
/// 牌号判定标准实体（表 Grading_Standard；一行对应一个具体牌号，元素口径与 Analysis_Result 一致：Al + 9 元素）。
/// </summary>
public sealed class GradingStandard
{
    /// <summary>表内固定的 9 个成分/杂质元素列顺序（与 Analysis_Result 对齐）。</summary>
    public static readonly IReadOnlyList<string> ElementNames =
        ["Si", "Fe", "Cu", "Mg", "Zn", "Mn", "Ti", "V", "Ga"];

    /// <summary>自增主键。</summary>
    public long StandardId { get; set; }

    /// <summary>铝锭类别：纯铝 / 铸造铝 / 变形铝。</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>具体牌号代号（如 Al99.70、ZL101-S、ZL101H、6061）。</summary>
    public string Grade { get; set; } = string.Empty;

    /// <summary>统一合成键（"类别-牌号"，如"纯铝-Al99.70"、"铸造铝-ZL101-S"；唯一索引）。</summary>
    public string AlloyType { get; set; } = string.Empty;

    /// <summary>注册下拉展示名（如"ZL101-S(砂型)"、"ZL101H(ZL101A)"；为空时直接展示 Grade）。</summary>
    public string? DisplayName { get; set; }

    /// <summary>可选别名（如 ZL101A → ZL101H；供铸造铝代号解析兼容）。</summary>
    public string? Alias { get; set; }

    /// <summary>依据标准号（如 GB/T 1196-2023、GB/T 1173、GB/T 3190）。</summary>
    public string StandardCode { get; set; } = string.Empty;

    /// <summary>排序序号（纯铝按此序从高纯度到低纯度自动定级；新增标准默认 100）。</summary>
    public int SortOrder { get; set; } = 100;

    /// <summary>Al 最小含量（%，纯铝使用；其余类别可空）。</summary>
    public double? AlMin { get; set; }

    /// <summary>其他单个杂质上限（%，可空表示不设限）。</summary>
    public double? OtherSingleMax { get; set; }

    /// <summary>其他单个杂质修约位数（默认 2）。</summary>
    public int OtherSingleDecimals { get; set; } = 2;

    /// <summary>杂质总和上限（%，可空表示不设限）。</summary>
    public double? TotalImpurityMax { get; set; }

    /// <summary>杂质总和修约位数（默认 2）。</summary>
    public int TotalImpurityDecimals { get; set; } = 2;

    /// <summary>9 个元素的标准限值（键为 Si/Fe/Cu/Mg/Zn/Mn/Ti/V/Ga；未收录或 Min/Max 均 null 表示不设限）。</summary>
    public Dictionary<string, ElementStandardSpec> ElementLimits { get; set; } = new();
}
