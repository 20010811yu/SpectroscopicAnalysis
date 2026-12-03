using SpectroscopicAnalysis.Host.Correction;
using Xunit;

namespace SpectroscopicAnalysis.Tests;

/// <summary>牌号标准限值查询用例（生产样详情"标准详情"弹窗数据源：纯铝/铸造铝/变形铝三类别 + 未匹配兜底）。</summary>
public sealed class StandardGradeLookupTests
{
    [Fact]
    public void 纯铝牌号_返回GB1196各元素上限与杂质总和()
    {
        var info = StandardGradeLookup.GetGradeStandard("纯铝-Al99.70");

        Assert.NotNull(info);
        Assert.Equal("GB/T 1196-2023", info!.StandardName);
        Assert.Null(info.NotEnteredHint);
        Assert.Contains(info.Rows, r => r.Item == "Al（Al99.70）" && r.Limit == ">=99.70%");
        Assert.Contains(info.Rows, r => r.Item == "Si" && r.Limit == "<=0.10%");
        Assert.Contains(info.Rows, r => r.Item == "Fe" && r.Limit == "<=0.20%");
        Assert.Contains(info.Rows, r => r.Item == "其他单个杂质" && r.Limit == "<=0.03%");
        Assert.Contains(info.Rows, r => r.Item == "杂质总和" && r.Limit == "<=0.30%");
    }

    [Fact]
    public void 纯铝未知牌号_返回null()
    {
        Assert.Null(StandardGradeLookup.GetGradeStandard("纯铝-Al99.99"));
    }

    [Fact]
    public void 铸造铝牌号_返回主区间与单档Fe上限()
    {
        var info = StandardGradeLookup.GetGradeStandard("铸造铝-ZL104-S");

        Assert.NotNull(info);
        Assert.Equal("GB/T 1173", info!.StandardName);
        Assert.Null(info.NotEnteredHint);
        Assert.Contains(info.Rows, r => r.Item == "Si" && r.Limit == "8.00%~10.50%");
        Assert.Contains(info.Rows, r => r.Item == "Mg" && r.Limit == "0.17%~0.35%");
        Assert.Contains(info.Rows, r => r.Item == "Fe" && r.Limit == "<=0.6%" && r.Note == "杂质上限");
    }

    [Fact]
    public void 铸造铝J档牌号_Fe上限为金属型档()
    {
        var info = StandardGradeLookup.GetGradeStandard("铸造铝-ZL101-J");

        Assert.NotNull(info);
        Assert.Contains(info!.Rows, r => r.Item == "Fe" && r.Limit == "<=0.9%");
    }

    [Fact]
    public void 铸造铝未知代号_返回null()
    {
        Assert.Null(StandardGradeLookup.GetGradeStandard("铸造铝-ZL999"));
    }

    [Fact]
    public void 变形铝类别_返回未录入提示()
    {
        var info = StandardGradeLookup.GetGradeStandard("变形铝-1060");

        Assert.NotNull(info);
        Assert.Equal("GB/T 3190", info!.StandardName);
        Assert.Equal("该牌号标准限值未录入，判级暂跳过", info.NotEnteredHint);
        Assert.Empty(info.Rows);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("原铝-Al99.70")]     // 历史遗留类别前缀不再匹配
    [InlineData("铸造铝")]            // 无代号
    [InlineData("铸造铝-ZL101")]      // 旧无后缀牌号（-S/-J 拆分后不再识别）
    [InlineData("铸造铝-ZL104")]      // 同上
    public void 未匹配输入_返回null(string? alloy)
    {
        Assert.Null(StandardGradeLookup.GetGradeStandard(alloy));
    }

    [Fact]
    public void 元素数值限值_纯铝上限与Al下限()
    {
        Assert.True(StandardGradeLookup.TryGetElementLimit("纯铝-Al99.70", "Si", out var si));
        Assert.Null(si.Min);
        Assert.Equal(0.10, si.Max);
        Assert.Equal(2, si.Decimals);
        Assert.False(si.IsMinAl);

        Assert.True(StandardGradeLookup.TryGetElementLimit("纯铝-Al99.70", "Al", out var al));
        Assert.Equal(99.70, al.Min);
        Assert.True(al.IsMinAl);
    }

    [Fact]
    public void 元素数值限值_铸造铝主区间与杂质上限()
    {
        Assert.True(StandardGradeLookup.TryGetElementLimit("铸造铝-ZL104-S", "Si", out var si));
        Assert.Equal(8.00, si.Min);
        Assert.Equal(10.50, si.Max);

        Assert.True(StandardGradeLookup.TryGetElementLimit("铸造铝-ZL104-S", "Fe", out var fe));
        Assert.Null(fe.Min);
        Assert.Equal(0.6, fe.Max);
    }

    [Fact]
    public void 元素数值限值_变形铝与未知返回false()
    {
        Assert.False(StandardGradeLookup.TryGetElementLimit("变形铝-1060", "Si", out _));
        Assert.False(StandardGradeLookup.TryGetElementLimit("纯铝-Al99.99", "Si", out _));
    }

    [Fact]
    public void 超标元素判定_纯铝下限与上限及杂质总和均准确识别()
    {
        var result = new Host.Data.Models.AnalysisResult
        {
            CorrectedElements = new Dictionary<string, double?>
            {
                ["Al"] = 99.65,   // 低于 >=99.70%
                ["Si"] = 0.12,    // 超过 <=0.10%
                ["Fe"] = 0.25,    // 超过 <=0.20%
                ["Cu"] = 0.005,   // 低于 <=0.007% 合格
            },
        };

        var exceeded = StandardGradeLookup.EvaluateExceededElements(result, "纯铝-Al99.70");

        Assert.Contains(exceeded, e => e.Element == "Al" && e.Summary.Contains("≥99.70%"));
        Assert.Contains(exceeded, e => e.Element == "Si" && e.Summary.Contains("≤0.10%"));
        Assert.Contains(exceeded, e => e.Element == "Fe" && e.Summary.Contains("≤0.20%"));
        Assert.Contains(exceeded, e => e.Element == "杂质总和" && e.Summary.Contains("≤0.30%"));
        Assert.DoesNotContain(exceeded, e => e.Element == "Cu");
    }

    [Fact]
    public void 超标元素判定_铸造铝主区间与杂质上限准确识别()
    {
        var result = new Host.Data.Models.AnalysisResult
        {
            CorrectedElements = new Dictionary<string, double?>
            {
                ["Si"] = 7.50,    // 低于 8.00~10.50%
                ["Mg"] = 0.25,    // 区间内合格
                ["Fe"] = 0.85,    // 超过 <=0.6%
            },
        };

        var exceeded = StandardGradeLookup.EvaluateExceededElements(result, "铸造铝-ZL104-S");

        Assert.Equal(2, exceeded.Count);
        Assert.Contains(exceeded, e => e.Element == "Si" && e.Summary.Contains("8.00~10.50%"));
        Assert.Contains(exceeded, e => e.Element == "Fe" && e.Summary.Contains("≤0.6%"));
    }

    [Fact]
    public void 裸纯铝待定级_标准详情返回最低档基准_超标判定按Al9900标红()
    {
        var info = StandardGradeLookup.GetGradeStandard("纯铝");
        Assert.NotNull(info);
        Assert.Equal("GB/T 1196-2023", info!.StandardName);
        Assert.Contains("待分析定级", info.NotEnteredHint);
        Assert.Contains(info.Rows, r => r.Item.Contains("Al99.00") && r.Limit == ">=99.00%");

        var failResult = new Host.Data.Models.AnalysisResult
        {
            CorrectedElements = new Dictionary<string, double?>
            {
                ["Al"] = 98.85,  // 低于 99.00%
                ["Fe"] = 0.65,   // 高于 Al99.00 上限 0.50%
                ["Si"] = 0.20,   // 低于 Al99.00 上限 0.30%
            },
        };
        var exceeded = StandardGradeLookup.EvaluateExceededElements(failResult, "纯铝");
        Assert.Contains(exceeded, e => e.Element == "Al");
        Assert.Contains(exceeded, e => e.Element == "Fe");
        Assert.DoesNotContain(exceeded, e => e.Element == "Si");
    }
}
