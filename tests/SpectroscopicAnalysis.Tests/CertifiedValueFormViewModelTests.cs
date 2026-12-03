using SpectroscopicAnalysis.Host.Data.Models;
using SpectroscopicAnalysis.Host.ViewModels;

namespace SpectroscopicAnalysis.Tests;

/// <summary>编辑/补录认证标准值弹窗表单 VM 单元测试（回填/额外元素保护/校验/提交反馈）。</summary>
public sealed class CertifiedValueFormViewModelTests
{
    [Fact]
    public async Task 编辑模式_回填核心元素并保留额外非标元素不丢失()
    {
        var existing = new List<SctCertifiedValue>
        {
            new() { SampleId = "SUS-101", Element = "Si", CertifiedValue = 0.0812, Unit = "%", Uncertainty = 0.0008 },
            new() { SampleId = "SUS-101", Element = "Cr", CertifiedValue = 0.012, Unit = "ppm", Uncertainty = null },
        };
        IReadOnlyList<SctCertifiedValue>? submitted = null;

        var opt = new CertifiedSampleOption("SUS-101", "SUS-101", "标准样", "—", null);
        var vm = new CertifiedValueFormViewModel(
            isEditMode: true,
            sampleOptions: new[] { opt },
            initialSample: opt,
            loadExisting: _ => existing,
            submitAsync: (_, list) =>
            {
                submitted = list;
                return Task.FromResult<string?>(null);
            });

        // 10 核心元素 + 1 额外元素 Cr
        Assert.Equal(11, vm.ElementValueInputs.Count);
        Assert.Equal("0.0812", vm.ElementValueInputs.Single(r => r.Element == "Si").ValueText);
        Assert.Equal("0.0008", vm.ElementValueInputs.Single(r => r.Element == "Si").UncertaintyText);
        Assert.Equal("0.012", vm.ElementValueInputs.Single(r => r.Element == "Cr").ValueText);

        await vm.ConfirmCommand.ExecuteAsync(null);

        Assert.True(vm.Confirmed);
        Assert.NotNull(submitted);
        Assert.Equal(2, submitted!.Count);
        Assert.Equal("ppm", submitted.Single(v => v.Element == "Cr").Unit);
    }

    [Fact]
    public async Task 新增模式_切换样品即时回填且表单校验拦截非法输入()
    {
        var submitCount = 0;
        var optA = new CertifiedSampleOption("CTL-A", "CTL-A · 检查样", "检查样", "纯铝-Al99.70", null);
        var optB = new CertifiedSampleOption("CTL-B", "CTL-B · 检查样", "检查样", "铸造铝-ZL101", "兼任 CTL-B-T");
        var vm = new CertifiedValueFormViewModel(
            isEditMode: false,
            sampleOptions: new[] { optA, optB },
            initialSample: optA,
            loadExisting: id => id == "CTL-B"
                ? new[] { new SctCertifiedValue { SampleId = "CTL-B", Element = "Si", CertifiedValue = 6.9, Unit = "%" } }
                : Array.Empty<SctCertifiedValue>(),
            submitAsync: (_, _) =>
            {
                submitCount++;
                return Task.FromResult<string?>(null);
            });

        // 初始 CTL-A 全空，尝试提交被全空提示拦截
        await vm.ConfirmCommand.ExecuteAsync(null);
        Assert.Equal(0, submitCount);
        Assert.False(vm.Confirmed);
        Assert.NotNull(vm.SubmitError);

        // 切换到 CTL-B 自动回填 Si=6.9 且清除错误
        vm.SelectedSample = optB;
        Assert.Null(vm.SubmitError);
        Assert.Equal("6.9", vm.ElementValueInputs.Single(r => r.Element == "Si").ValueText);
        Assert.Equal("兼任 CTL-B-T", vm.TwinHint);

        // 仅填不确定度不填标准值 + 越界值 + 负不确定度均拦截
        var alRow = vm.ElementValueInputs.Single(r => r.Element == "Al");
        alRow.UncertaintyText = "0.01";
        var feRow = vm.ElementValueInputs.Single(r => r.Element == "Fe");
        feRow.ValueText = "120";
        feRow.UncertaintyText = "-0.5";

        await vm.ConfirmCommand.ExecuteAsync(null);
        Assert.Equal(0, submitCount);
        Assert.False(vm.Confirmed);
        Assert.NotNull(alRow.ValueError);
        Assert.NotNull(feRow.ValueError);
        Assert.NotNull(feRow.UncertaintyError);
    }

    [Fact]
    public async Task 提交失败时展示错误且不关闭弹窗_取消时发通知关窗()
    {
        var opt = new CertifiedSampleOption("CTL-1", "CTL-1", "检查样", "纯铝-Al99.70", null);
        var vm = new CertifiedValueFormViewModel(
            isEditMode: true,
            sampleOptions: new[] { opt },
            initialSample: opt,
            loadExisting: _ => new[] { new SctCertifiedValue { SampleId = "CTL-1", Element = "Al", CertifiedValue = 99.7, Unit = "%" } },
            submitAsync: (_, _) => Task.FromResult<string?>("数据库忙"));

        await vm.ConfirmCommand.ExecuteAsync(null);
        Assert.False(vm.Confirmed);
        Assert.Equal("数据库忙", vm.SubmitError);

        var notified = false;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CertifiedValueFormViewModel.Confirmed))
            {
                notified = true;
            }
        };
        vm.CancelCommand.Execute(null);
        Assert.True(notified);
        Assert.False(vm.Confirmed);
    }
}
