using SpectroscopicAnalysis.Host.Correction;

namespace SpectroscopicAnalysis.Tests;

/// <summary>
/// 纯铝成分标准判定用例（GB/T 1196-2023 表1 + GB/T 8170 修约比较 + 自动定级）。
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

// ==================== 铸造铝合金判定（GB/T 1173 表3/表4） ====================

public class CastingAlloyEvaluatorTests
{
    [Fact]
    public void 代号解析_支持别名与大小写()
    {
        Assert.True(CompositionStandards.TryParseCastingAlloyCode("铸造铝-ZL104-S", out var code1));
        Assert.Equal("ZL104-S", code1);
        Assert.False(CompositionStandards.TryParseCastingAlloyCode("铸造铝-ZL104", out _));   // 旧无后缀牌号不再识别
        Assert.False(CompositionStandards.TryParseCastingAlloyCode("铸造铝-ZL101", out _));   // 同上
        Assert.True(CompositionStandards.TryParseCastingAlloyCode("铸造铝-ZL101A", out var code2));
        Assert.Equal("ZL101H", code2);   // 别名归一
        Assert.True(CompositionStandards.TryParseCastingAlloyCode("铸造铝-AlSi7MgE", out var code3));
        Assert.Equal("AlSi7MgE", code3);
        Assert.True(CompositionStandards.TryParseCastingAlloyCode("铸造铝-AlSi7Mg", out var code4));
        Assert.Equal("AlSi7Mg", code4);
        Assert.False(CompositionStandards.TryParseCastingAlloyCode("纯铝", out _));        // 非铸造铝前缀
        Assert.False(CompositionStandards.TryParseCastingAlloyCode("铸造铝-ABC999", out _)); // 未知代号
    }

    [Fact]
    public void ZL104_S档主元素区间内_判定合格()
    {
        // Si 9.0∈[8,10.5]、Mg 0.25∈[0.17,0.35]、Mn 0.3∈[0.2,0.5]；Fe 0.55 ≤ S 档 0.6
        var result = CompositionStandardEvaluator.EvaluateCastingAlloy("ZL104-S", new Dictionary<string, double>
        {
            ["Si"] = 9.0, ["Mg"] = 0.25, ["Mn"] = 0.3, ["Fe"] = 0.55,
        });
        Assert.True(result.IsPass);
        Assert.Equal("ZL104-S", result.AlloyCode);
        Assert.Null(result.FeClass);   // 档别由牌号后缀表达，不再自动分档
        Assert.Empty(result.FailedItems);
    }

    [Fact]
    public void ZL104_主元素超区间_判定不合格()
    {
        // Si 11.5 超 [8,10.5]；Mn 0.1 低于 [0.2,0.5]
        var result = CompositionStandardEvaluator.EvaluateCastingAlloy("ZL104-S", new Dictionary<string, double>
        {
            ["Si"] = 11.5, ["Mg"] = 0.25, ["Mn"] = 0.1,
        });
        Assert.False(result.IsPass);
        Assert.Contains(result.FailedItems, f => f.StartsWith("Si"));
        Assert.Contains(result.FailedItems, f => f.StartsWith("Mn"));
    }

    [Fact]
    public void 纯铝全不达标_按最宽松Al9900给出超限而非Al996E()
    {
        // Si=0.55 超 Al99.00 上限(0.5%)，Fe=0.60 超 Al99.00 上限(0.5%)，Al=99.05 ≥ 99.00
        var result = CompositionStandardEvaluator.EvaluateRawAluminum(new Dictionary<string, double>
        {
            ["Al"] = 99.05, ["Si"] = 0.55, ["Fe"] = 0.60,
        });

        Assert.False(result.IsPass);
        Assert.Null(result.Grade);
        // 若误用 Al99.6E（AlMin=99.60）会出现 Al 超限；正确用 Al99.00 则仅按 Al99.00 报 Si/Fe
        Assert.DoesNotContain(result.FailedItems, f => f.StartsWith("Al"));
        Assert.Contains(result.FailedItems, f => f.StartsWith("Si") && f.Contains("Al99.00"));
        Assert.Contains(result.FailedItems, f => f.StartsWith("Fe") && f.Contains("Al99.00"));
    }

    [Fact]
    public void SCT调度合金匹配_纯铝大类互通且非纯铝严格精确匹配()
    {
        Assert.True(CompositionStandards.IsAlloyScheduleMatch("纯铝-Al99.70", "纯铝"));
        Assert.True(CompositionStandards.IsAlloyScheduleMatch("纯铝-Al99.85", "纯铝-Al99.70"));
        Assert.True(CompositionStandards.IsAlloyScheduleMatch("纯铝", "纯铝-Al99.00"));
        Assert.False(CompositionStandards.IsAlloyScheduleMatch("纯铝-Al99.70", "铸造铝-ZL101-S"));
        Assert.False(CompositionStandards.IsAlloyScheduleMatch("铸造铝-ZL101-S", "铸造铝-ZL101-J"));
        Assert.True(CompositionStandards.IsAlloyScheduleMatch("铸造铝-ZL101-S", "铸造铝-ZL101-S"));
    }

    [Fact]
    public void ZL101_Fe按所选档别单档上限判定()
    {
        // Fe 0.55：ZL101-S（砂型 ≤0.5）超限不合格；ZL101-J（金属型 ≤0.9）合格——档别由注册选定，不自动分档
        var sFail = CompositionStandardEvaluator.EvaluateCastingAlloy("ZL101-S", new Dictionary<string, double>
        {
            ["Si"] = 7.0, ["Mg"] = 0.35, ["Ti"] = 0.15, ["Fe"] = 0.55,
        });
        Assert.False(sFail.IsPass);
        Assert.Contains(sFail.FailedItems, f => f.StartsWith("Fe"));

        var jPass = CompositionStandardEvaluator.EvaluateCastingAlloy("ZL101-J", new Dictionary<string, double>
        {
            ["Si"] = 7.0, ["Mg"] = 0.35, ["Ti"] = 0.15, ["Fe"] = 0.55,
        });
        Assert.True(jPass.IsPass);
        Assert.Null(jPass.FeClass);

        // Fe 1.0：超 J 档（0.9）→ -J 同样不合格
        var fail = CompositionStandardEvaluator.EvaluateCastingAlloy("ZL101-J", new Dictionary<string, double>
        {
            ["Si"] = 7.0, ["Mg"] = 0.35, ["Ti"] = 0.15, ["Fe"] = 1.0,
        });
        Assert.False(fail.IsPass);
        Assert.Contains(fail.FailedItems, f => f.StartsWith("Fe"));
    }

    [Fact]
    public void 其它杂质分量与总量_按表4限值判定()
    {
        // AlSi7Mg：主元素达标；Ni 0.05 超其它杂质分量限 0.03；Ni+Cr=0.09 超总量限 0.10？0.05+0.04=0.09 ≤ 0.10 → 仅分量超
        var result = CompositionStandardEvaluator.EvaluateCastingAlloy("AlSi7Mg", new Dictionary<string, double>
        {
            ["Si"] = 7.0, ["Mg"] = 0.35, ["Ti"] = 0.15, ["Fe"] = 0.10, ["Ni"] = 0.05,
        });
        Assert.False(result.IsPass);
        Assert.Contains(result.FailedItems, f => f.StartsWith("Ni"));

        // Ni 0.02 ≤ 分量限 0.03 → 合格
        var pass = CompositionStandardEvaluator.EvaluateCastingAlloy("AlSi7Mg", new Dictionary<string, double>
        {
            ["Si"] = 7.0, ["Mg"] = 0.35, ["Ti"] = 0.15, ["Fe"] = 0.10, ["Ni"] = 0.02,
        });
        Assert.True(pass.IsPass);
    }

    [Fact]
    public void ZL201_主元素Cu_Mn_Ti区间判定()
    {
        // Cu 5.0∈[4.5,5.3]、Mn 0.8∈[0.6,1.0]、Ti 0.25∈[0.15,0.35]
        var pass = CompositionStandardEvaluator.EvaluateCastingAlloy("ZL201", new Dictionary<string, double>
        {
            ["Cu"] = 5.0, ["Mn"] = 0.8, ["Ti"] = 0.25,
        });
        Assert.True(pass.IsPass);

        // Cu 6.0 超上限
        var fail = CompositionStandardEvaluator.EvaluateCastingAlloy("ZL201", new Dictionary<string, double>
        {
            ["Cu"] = 6.0, ["Mn"] = 0.8, ["Ti"] = 0.25,
        });
        Assert.False(fail.IsPass);
        Assert.Contains(fail.FailedItems, f => f.StartsWith("Cu"));
    }

    [Fact]
    public void 主元素缺失_判定不合格()
    {
        // ZL101-J 缺 Si 实测 → 主元素缺失计入超限
        var result = CompositionStandardEvaluator.EvaluateCastingAlloy("ZL101-J", new Dictionary<string, double>
        {
            ["Mg"] = 0.35, ["Ti"] = 0.15,
        });
        Assert.False(result.IsPass);
        Assert.Contains(result.FailedItems, f => f.StartsWith("Si"));
    }

    [Fact]
    public void 补齐GB1173_2013铸造铝牌号_代号解析与S_J差异判定()
    {
        // 抽查四大家族代表牌号均可解析
        Assert.True(CompositionStandards.TryParseCastingAlloyCode("铸造铝-ZL102-S", out var c1) && c1 == "ZL102-S");
        Assert.True(CompositionStandards.TryParseCastingAlloyCode("铸造铝-ZL201-J", out var c2) && c2 == "ZL201-J");
        Assert.True(CompositionStandards.TryParseCastingAlloyCode("铸造铝-ZL205A-S", out var c3) && c3 == "ZL205A-S");
        Assert.True(CompositionStandards.TryParseCastingAlloyCode("铸造铝-ZL301", out var c4) && c4 == "ZL301");
        Assert.True(CompositionStandards.TryParseCastingAlloyCode("铸造铝-ZL402-J", out var c5) && c5 == "ZL402-J");

        // ZL102：Fe 0.85 → S 档(≤0.7) 不合格，J 档(≤1.0) 合格
        var zl102Data = new Dictionary<string, double> { ["Si"] = 11.5, ["Fe"] = 0.85 };
        Assert.False(CompositionStandardEvaluator.EvaluateCastingAlloy("ZL102-S", zl102Data).IsPass);
        Assert.True(CompositionStandardEvaluator.EvaluateCastingAlloy("ZL102-J", zl102Data).IsPass);

        // ZL205A-S：含主元素 V 0.05~0.30 与 Fe ≤0.15
        var zl205Pass = CompositionStandardEvaluator.EvaluateCastingAlloy("ZL205A-S", new Dictionary<string, double>
        {
            ["Cu"] = 5.0, ["Mn"] = 0.4, ["Ti"] = 0.20, ["V"] = 0.15, ["Fe"] = 0.14,
        });
        Assert.True(zl205Pass.IsPass);

        // ZL402-S：Mn 按表 1 主元素区间 0.2~0.5 判定（0.35 合格，0.10 不合格）
        var zl402Pass = CompositionStandardEvaluator.EvaluateCastingAlloy("ZL402-S", new Dictionary<string, double>
        {
            ["Mg"] = 0.55, ["Zn"] = 5.8, ["Mn"] = 0.35, ["Ti"] = 0.20, ["Fe"] = 0.4,
        });
        Assert.True(zl402Pass.IsPass);
        var zl402Fail = CompositionStandardEvaluator.EvaluateCastingAlloy("ZL402-S", new Dictionary<string, double>
        {
            ["Mg"] = 0.55, ["Zn"] = 5.8, ["Mn"] = 0.10, ["Ti"] = 0.20, ["Fe"] = 0.4,
        });
        Assert.False(zl402Fail.IsPass);
        Assert.Contains(zl402Fail.FailedItems, f => f.StartsWith("Mn"));
    }
}
