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
}
