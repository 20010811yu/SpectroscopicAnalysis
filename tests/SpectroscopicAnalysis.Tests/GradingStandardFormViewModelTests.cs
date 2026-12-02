using SpectroscopicAnalysis.Host.Correction;
using SpectroscopicAnalysis.Host.Data.Models;
using SpectroscopicAnalysis.Host.ViewModels;

namespace SpectroscopicAnalysis.Tests;

/// <summary>新增判定标准弹窗表单 ViewModel 测试：类别联动标准号、字段/数值/上下限校验与提交流程。</summary>
public sealed class GradingStandardFormViewModelTests
{
    [Fact]
    public void 类别切换_联动默认标准号()
    {
        var vm = new GradingStandardFormViewModel(_ => Task.FromResult<string?>(null));
        Assert.Equal("GB/T 1196-2023", vm.StandardCode);

        vm.SelectedCategory = CompositionStandards.CastingAlloyPrefix;
        Assert.Equal("GB/T 1173", vm.StandardCode);

        vm.SelectedCategory = CompositionStandards.WroughtAlloyPrefix;
        Assert.Equal("GB/T 3190", vm.StandardCode);
    }

    [Fact]
    public async Task Confirm_缺牌号或标准号_就地提示且不提交()
    {
        var submitted = false;
        var vm = new GradingStandardFormViewModel(_ =>
        {
            submitted = true;
            return Task.FromResult<string?>(null);
        });
        vm.StandardCode = "";

        await vm.ConfirmCommand.ExecuteAsync(null);

        Assert.False(submitted);
        Assert.Equal("请填写牌号", vm.GradeError);
        Assert.Equal("请填写依据标准号", vm.StandardCodeError);
        Assert.False(vm.Confirmed);
    }

    [Fact]
    public async Task Confirm_元素下限大于上限或小数位越界_拦截提交()
    {
        var vm = new GradingStandardFormViewModel(_ => Task.FromResult<string?>(null));
        vm.Grade = "6061";
        var si = vm.ElementInputs.Single(e => e.Element == "Si");
        si.MinText = "1.2";
        si.MaxText = "0.8";

        await vm.ConfirmCommand.ExecuteAsync(null);
        Assert.False(vm.Confirmed);
        Assert.Contains("下限不能大于上限", vm.SubmitError);

        si.MinText = "0.4";
        si.MaxText = "0.8";
        si.DecimalsText = "9";
        await vm.ConfirmCommand.ExecuteAsync(null);
        Assert.False(vm.Confirmed);
        Assert.Contains("小数位数", vm.SubmitError);
    }

    [Fact]
    public async Task Confirm_合法输入_装配实体并置Confirmed()
    {
        GradingStandard? saved = null;
        var vm = new GradingStandardFormViewModel(entity =>
        {
            saved = entity;
            return Task.FromResult<string?>(null);
        });
        vm.SelectedCategory = CompositionStandards.WroughtAlloyPrefix;
        vm.Grade = "6061";
        vm.OtherSingleMaxText = "0.05";
        vm.TotalImpurityMaxText = "0.15";
        var si = vm.ElementInputs.Single(e => e.Element == "Si");
        si.MinText = "0.40";
        si.MaxText = "0.80";
        si.DecimalsText = "2";
        var fe = vm.ElementInputs.Single(e => e.Element == "Fe");
        fe.MaxText = "0.70";

        await vm.ConfirmCommand.ExecuteAsync(null);

        Assert.True(vm.Confirmed);
        Assert.NotNull(saved);
        Assert.Equal("变形铝-6061", saved.AlloyType);
        Assert.Equal("GB/T 3190", saved.StandardCode);
        Assert.Equal(2, saved.ElementLimits.Count);
        Assert.Equal(0.40, saved.ElementLimits["Si"].Min);
        Assert.Equal(0.80, saved.ElementLimits["Si"].Max);
        Assert.Null(saved.ElementLimits["Fe"].Min);
        Assert.Equal(0.70, saved.ElementLimits["Fe"].Max);
    }
}
