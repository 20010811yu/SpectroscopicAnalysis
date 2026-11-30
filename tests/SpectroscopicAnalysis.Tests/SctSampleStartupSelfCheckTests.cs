using SpectroscopicAnalysis.Host.Data.Models;
using SpectroscopicAnalysis.Host.LoggingAlarm;
using SpectroscopicAnalysis.Host.SampleManager;
using SpectroscopicAnalysis.Tests;

namespace SpectroscopicAnalysis.Tests;

/// <summary>SCT 样品启动自查测试：需测高/过薄禁用样品进报警面板（附货架号），正常样品不报（错误码 5008）。</summary>
public sealed class SctSampleStartupSelfCheckTests
{
    private static SctSample Make(string id, string status, string? rack = "B03") => new()
    {
        SampleId = id,
        SampleName = $"样品 {id}",
        SampleType = SampleType.SettingUp,
        RackPosition = rack,
        InitialThickness = 12,
        CurrentThickness = status == SampleStatus.Disabled ? 4 : 12,
        MinThickness = 8,
        UsageCount = 0,
        MaxUsageCount = 50,
        Status = status,
    };

    private static (SctSampleStartupSelfCheck Check, FakeErrorCollector Errors) Create(FakeSampleRepository repo)
    {
        var errors = new FakeErrorCollector();
        return (new SctSampleStartupSelfCheck(repo, errors, new SystemLogCollector()), errors);
    }

    [Fact]
    public void 全部正常样品_不产生报警()
    {
        var repo = new FakeSampleRepository();
        repo.Store.Add(Make("SUS-001", SampleStatus.Normal));
        repo.Store.Add(Make("TS-6061", SampleType.TypeStd));
        var (check, errors) = Create(repo);

        var count = check.Run();

        Assert.Equal(0, count);
        Assert.Empty(errors.Collected);
    }

    [Fact]
    public void 需测高样品_报警并附货架号()
    {
        var repo = new FakeSampleRepository();
        repo.Store.Add(Make("SUS-001", SampleStatus.NeedMeasure));
        var (check, errors) = Create(repo);

        var count = check.Run();

        Assert.Equal(1, count);
        var alarm = Assert.Single(errors.Collected);
        Assert.Equal(ErrorCodes.SctSampleStartupCheck, alarm.Code);
        Assert.Equal("SUS-001", alarm.SampleId);
        Assert.Contains("需测高", alarm.Message);
        Assert.Contains("货架 B03", alarm.Message);
    }

    [Fact]
    public void 过薄禁用样品_报警提示更换()
    {
        var repo = new FakeSampleRepository();
        repo.Store.Add(Make("SUS-002", SampleStatus.Disabled));
        var (check, errors) = Create(repo);

        var count = check.Run();

        Assert.Equal(1, count);
        var alarm = Assert.Single(errors.Collected);
        Assert.Equal(ErrorCodes.SctSampleStartupCheck, alarm.Code);
        Assert.Contains("过薄已禁用报废", alarm.Message);
        Assert.Contains("请更换", alarm.Message);
        Assert.Contains("货架 B03", alarm.Message);
    }

    [Fact]
    public void 混合状态_仅异常样品逐条报警且架位未登记有兜底()
    {
        var repo = new FakeSampleRepository();
        repo.Store.Add(Make("SUS-001", SampleStatus.Normal));
        repo.Store.Add(Make("SUS-002", SampleStatus.NeedMeasure));
        repo.Store.Add(Make("SUS-003", SampleStatus.Disabled, rack: null));   // 架位未登记 → "未登记"兜底
        repo.Store.Add(Make("CTL-004", SampleStatus.Warning));                // Warning 不属于自查异常
        var (check, errors) = Create(repo);

        var count = check.Run();

        Assert.Equal(2, count);
        Assert.Equal(2, errors.Collected.Count);
        Assert.Contains(errors.Collected, c => c.SampleId == "SUS-002" && c.Message.Contains("货架 B03"));
        Assert.Contains(errors.Collected, c => c.SampleId == "SUS-003" && c.Message.Contains("货架 未登记"));
        Assert.DoesNotContain(errors.Collected, c => c.SampleId == "SUS-001");
        Assert.DoesNotContain(errors.Collected, c => c.SampleId == "CTL-004");
    }

    [Fact]
    public void 空库_自查完成不报警()
    {
        var (check, errors) = Create(new FakeSampleRepository());

        var count = check.Run();

        Assert.Equal(0, count);
        Assert.Empty(errors.Collected);
    }
}
