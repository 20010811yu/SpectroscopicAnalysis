using SpectroscopicAnalysis.Host.Correction;

namespace SpectroscopicAnalysis.Tests;

/// <summary>
/// 原铝成分标准判定用例（GB/T 1196-2023 表1 + GB/T 8170 修约比较 + 自动定级）。
/// </summary>
public class CompositionStandardEvaluatorTests
{
    [Fact]
    public void 修约比较_五成双_恰为限值一半进位判定()
    {
        // GB/T 8170：0.105 按两位修约 → 0.10（5 前为偶数 0，舍去）→ 不超 0.10 上限
        Assert.True(CompositionStandards.MeetsLimit(0.105, new CompositionStandards.LimitItem(0.10, 2)));
        // 0.115 按两位修约 → 0.12（5 前为奇数 1，进位）→ 超 0.10 上限
        Assert.False(CompositionStandards.MeetsLimit(0.115, new CompositionStandards.LimitItem(0.10, 2)));
        // 0.1049 按两位修约 → 0.10
        Assert.True(CompositionStandards.MeetsLimit(0.1049, new CompositionStandards.LimitItem(0.10, 2)));
        // 0.1051 按两位修约 → 0.11
        Assert.False(CompositionStandards.MeetsLimit(0.1051, new CompositionStandards.LimitItem(0.10, 2)));
    }

    [Fact]
    public void 全元素达标高纯样_定级最高牌号Al99_85()
    {
        // 杂质总和 0.149 ≤ 0.15（Al99.85 总和限），Al = 100 − 0.15（表注 a 修约）= 99.85 ≥ 99.85
        var result = CompositionStandardEvaluator.EvaluateRawAluminum(new Dictionary<string, double>
        {
            ["Si"] = 0.04, ["Fe"] = 0.06, ["Cu"] = 0.004, ["Ga"] = 0.02,
            ["Mg"] = 0.005, ["Zn"] = 0.01, ["V"] = 0.005, ["Ti"] = 0.005,
        });
        Assert.True(result.IsPass);
        Assert.Equal("Al99.85", result.Grade);
        Assert.Empty(result.FailedItems);
    }

    [Fact]
    public void Si超最高牌号限但满足次牌号_自动降级Al99_80()
    {
        // Si 0.09 超 Al99.85 限（0.08），恰达 Al99.80 限（0.09，修约比较含等号）；总和 0.192 ≤ 0.20
        var result = CompositionStandardEvaluator.EvaluateRawAluminum(new Dictionary<string, double>
        {
            ["Si"] = 0.09, ["Fe"] = 0.05, ["Cu"] = 0.004, ["Ga"] = 0.02,
            ["Mg"] = 0.008, ["Zn"] = 0.01, ["V"] = 0.005, ["Ti"] = 0.005,
        });
        Assert.True(result.IsPass);
        Assert.Equal("Al99.80", result.Grade);
    }

    [Fact]
    public void E系牌号_Mn上限参与判定()
    {
        // Mn 0.006 超 Al99.7E 限（0.005），普通牌号 Mn 不设限；Si 0.12 使 99.85/99.80/99.70 均超 Si 限；
        // 总和 0.299 ≤ 0.30、Al = 99.701 ≥ 99.60 → 顺延定级 Al99.60
        var result = CompositionStandardEvaluator.EvaluateRawAluminum(new Dictionary<string, double>
        {
            ["Si"] = 0.12, ["Fe"] = 0.06, ["Cu"] = 0.008, ["Ga"] = 0.02,
            ["Mg"] = 0.02, ["Zn"] = 0.025, ["V"] = 0.01, ["Ti"] = 0.01, ["Mn"] = 0.006,
        });
        Assert.True(result.IsPass);
        Assert.Equal("Al99.60", result.Grade);
    }

    [Fact]
    public void 其他单个元素_按牌号其他单个上限判定()
    {
        // Ni 0.05：未列入元素表，按 Al99.85 其他单个限 0.015 判超；最宽松 Al99.00 限 0.05（修约后相等达标）→ 定级 Al99.00
        var result = CompositionStandardEvaluator.EvaluateRawAluminum(new Dictionary<string, double>
        {
            ["Si"] = 0.05, ["Fe"] = 0.10, ["Cu"] = 0.004, ["Ga"] = 0.02,
            ["Mg"] = 0.01, ["Zn"] = 0.02, ["V"] = 0.01, ["Ti"] = 0.01, ["Ni"] = 0.05,
        });
        Assert.True(result.IsPass);
        Assert.Equal("Al99.00", result.Grade);
    }

    [Fact]
    public void 全部牌号不达标_IsPass失败并列出超限项()
    {
        // Fe 0.60 超 Al99.00 限 0.50（最宽松牌号）；总和 0.95 超 1.00
        var result = CompositionStandardEvaluator.EvaluateRawAluminum(new Dictionary<string, double>
        {
            ["Si"] = 0.35, ["Fe"] = 0.60,
        });
        Assert.False(result.IsPass);
        Assert.Null(result.Grade);
        Assert.NotEmpty(result.FailedItems);
        Assert.Contains(result.FailedItems, f => f.StartsWith("Fe"));
    }

    [Fact]
    public void Al含量不足_判定失败()
    {
        // 杂质总和 1.2 → Al = 98.8 < 99.00（最低牌号下限）
        var result = CompositionStandardEvaluator.EvaluateRawAluminum(new Dictionary<string, double>
        {
            ["Si"] = 0.40, ["Fe"] = 0.40, ["Cu"] = 0.02, ["Ga"] = 0.05,
            ["Mg"] = 0.05, ["Zn"] = 0.05, ["V"] = 0.03, ["Ti"] = 0.03, ["Cr"] = 0.17,
        });
        Assert.False(result.IsPass);
        Assert.Contains(result.FailedItems, f => f.StartsWith("Al"));
    }

    [Fact]
    public void 修约比较_边界恰等限值_判定合格()
    {
        // Si 0.08（Al99.85 Si 限 0.08）修约后相等达标；杂质总和恰 0.150（修约后等总和限）→ Al = 99.85 → 定级 Al99.85
        var result = CompositionStandardEvaluator.EvaluateRawAluminum(new Dictionary<string, double>
        {
            ["Si"] = 0.08, ["Fe"] = 0.038, ["Cu"] = 0.004, ["Ga"] = 0.012,
            ["Mg"] = 0.005, ["Zn"] = 0.005, ["V"] = 0.003, ["Ti"] = 0.003,
        });
        Assert.True(result.IsPass);
        Assert.Equal("Al99.85", result.Grade);
    }
}
