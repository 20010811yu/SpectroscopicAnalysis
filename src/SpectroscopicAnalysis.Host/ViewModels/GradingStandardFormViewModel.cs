using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpectroscopicAnalysis.Host.Correction;
using SpectroscopicAnalysis.Host.Data.Models;

namespace SpectroscopicAnalysis.Host.ViewModels;

/// <summary>新增判定标准弹窗中单个元素的限值输入行（纯数据状态，不含 WPF 类型）。</summary>
public sealed partial class ElementLimitInput : ObservableObject
{
    public string Element { get; }

    [ObservableProperty]
    private string _minText = string.Empty;

    [ObservableProperty]
    private string _maxText = string.Empty;

    [ObservableProperty]
    private string _decimalsText = "2";

    public ElementLimitInput(string element) => Element = element;
}

/// <summary>
/// 新增判定标准表单 ViewModel（样品档案「＋ 新增判定标准」弹窗用；纯表单状态 + 确认/取消命令）。
/// 写库与查重在调用方经提交委托执行（VM 不依赖仓储与窗口，符合开发规范 3.3）。
/// </summary>
public sealed partial class GradingStandardFormViewModel : ObservableObject
{
    private readonly Func<GradingStandard, Task<string?>> _submitAsync;

    /// <summary>铝锭类别下拉选项（纯铝/铸造铝/变形铝）。</summary>
    public IReadOnlyList<string> CategoryOptions { get; } = CompositionStandards.IngotCategoryOptions;

    /// <summary>9 个固定元素限值输入行（Si/Fe/Cu/Mg/Zn/Mn/Ti/V/Ga）。</summary>
    public IReadOnlyList<ElementLimitInput> ElementInputs { get; } =
        GradingStandard.ElementNames.Select(e => new ElementLimitInput(e)).ToList();

    [ObservableProperty]
    private string _selectedCategory = CompositionStandards.RawAluminumAlloyPrefix;

    [ObservableProperty]
    private string _grade = string.Empty;

    [ObservableProperty]
    private string _displayName = string.Empty;

    [ObservableProperty]
    private string _alias = string.Empty;

    [ObservableProperty]
    private string _standardCode = "GB/T 1196-2023";

    [ObservableProperty]
    private string _alMinText = string.Empty;

    [ObservableProperty]
    private string _otherSingleMaxText = string.Empty;

    [ObservableProperty]
    private string _totalImpurityMaxText = string.Empty;

    [ObservableProperty]
    private string? _gradeError;

    [ObservableProperty]
    private string? _standardCodeError;

    [ObservableProperty]
    private string? _submitError;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private bool _isSubmitting;

    private bool _confirmed;

    /// <summary>弹窗结果（弹窗宿主监听变更关窗：true=提交成功；false=取消；不做同值守卫以确保取消必发通知）。</summary>
    public bool Confirmed
    {
        get => _confirmed;
        private set
        {
            _confirmed = value;
            OnPropertyChanged();
        }
    }

    public GradingStandardFormViewModel(Func<GradingStandard, Task<string?>> submitAsync)
    {
        _submitAsync = submitAsync;
    }

    partial void OnSelectedCategoryChanged(string value)
    {
        // 切换类别时给出对应国标默认建议值（用户可自行修改为厂标/企标号）
        StandardCode = value switch
        {
            CompositionStandards.RawAluminumAlloyPrefix => "GB/T 1196-2023",
            CompositionStandards.CastingAlloyPrefix => "GB/T 1173",
            CompositionStandards.WroughtAlloyPrefix => "GB/T 3190",
            _ => StandardCode,
        };
        SubmitError = null;
    }

    partial void OnGradeChanged(string value)
    {
        GradeError = null;
        SubmitError = null;
    }

    partial void OnStandardCodeChanged(string value)
    {
        StandardCodeError = null;
        SubmitError = null;
    }

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private async Task ConfirmAsync()
    {
        if (IsSubmitting)
        {
            return;
        }

        SubmitError = null;
        if (!TryBuildEntity(out var entity, out var error))
        {
            if (error is not null)
            {
                SubmitError = error;
            }
            return;
        }

        IsSubmitting = true;
        try
        {
            var submitError = await _submitAsync(entity!);
            if (submitError is not null)
            {
                SubmitError = submitError;
                return;
            }

            Confirmed = true;
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    private bool CanConfirm() => !IsSubmitting;

    [RelayCommand]
    private void Cancel() => Confirmed = false;

    /// <summary>校验并装配 GradingStandard 实体；字段错误直接落字段属性，数值/元素错误返回汇总消息。</summary>
    internal bool TryBuildEntity(out GradingStandard? entity, out string? summaryError)
    {
        entity = null;
        summaryError = null;
        var valid = true;

        var grade = Grade.Trim();
        if (string.IsNullOrWhiteSpace(grade))
        {
            GradeError = "请填写牌号";
            valid = false;
        }

        var stdCode = StandardCode.Trim();
        if (string.IsNullOrWhiteSpace(stdCode))
        {
            StandardCodeError = "请填写依据标准号";
            valid = false;
        }

        if (!TryParseOptionalNonNegative(AlMinText, out var alMin, out var alErr))
        {
            summaryError = $"Al 下限{alErr}";
            valid = false;
        }
        else if (alMin is > 100)
        {
            summaryError = "Al 下限不能大于 100%";
            valid = false;
        }

        if (valid && !TryParseOptionalNonNegative(OtherSingleMaxText, out var otherMax, out var otherErr))
        {
            summaryError = $"其他单个杂质上限{otherErr}";
            valid = false;
        }
        else
        {
            TryParseOptionalNonNegative(OtherSingleMaxText, out otherMax, out _);
        }

        if (valid && !TryParseOptionalNonNegative(TotalImpurityMaxText, out var totalMax, out var totalErr))
        {
            summaryError = $"杂质总和上限{totalErr}";
            valid = false;
        }
        else
        {
            TryParseOptionalNonNegative(TotalImpurityMaxText, out totalMax, out _);
        }

        var limits = new Dictionary<string, ElementStandardSpec>();
        foreach (var input in ElementInputs)
        {
            var hasMin = !string.IsNullOrWhiteSpace(input.MinText);
            var hasMax = !string.IsNullOrWhiteSpace(input.MaxText);
            if (!hasMin && !hasMax)
            {
                continue;
            }

            if (!TryParseOptionalNonNegative(input.MinText, out var min, out var minErr))
            {
                summaryError ??= $"元素 {input.Element} 下限{minErr}";
                valid = false;
                continue;
            }
            if (!TryParseOptionalNonNegative(input.MaxText, out var max, out var maxErr))
            {
                summaryError ??= $"元素 {input.Element} 上限{maxErr}";
                valid = false;
                continue;
            }
            if (min is not null && max is not null && min.Value > max.Value)
            {
                summaryError ??= $"元素 {input.Element} 下限不能大于上限";
                valid = false;
                continue;
            }

            var decimals = 2;
            if (!string.IsNullOrWhiteSpace(input.DecimalsText))
            {
                if (!int.TryParse(input.DecimalsText.Trim(), out decimals) || decimals is < 0 or > 4)
                {
                    summaryError ??= $"元素 {input.Element} 小数位数必须为 0–4 的整数";
                    valid = false;
                    continue;
                }
            }

            limits[input.Element] = new ElementStandardSpec(min, max, decimals);
        }

        if (!valid)
        {
            return false;
        }

        var display = string.IsNullOrWhiteSpace(DisplayName) ? grade : DisplayName.Trim();
        var alias = string.IsNullOrWhiteSpace(Alias) ? null : Alias.Trim();
        entity = new GradingStandard
        {
            Category = SelectedCategory,
            Grade = grade,
            AlloyType = $"{SelectedCategory}-{grade}",
            DisplayName = display,
            Alias = alias,
            StandardCode = stdCode,
            SortOrder = 100,
            AlMin = alMin,
            OtherSingleMax = otherMax,
            OtherSingleDecimals = 2,
            TotalImpurityMax = totalMax,
            TotalImpurityDecimals = 2,
            ElementLimits = limits,
        };
        return true;
    }

    private static bool TryParseOptionalNonNegative(string text, out double? value, out string? error)
    {
        value = null;
        error = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!double.TryParse(text.Trim(), out var parsed) || double.IsNaN(parsed) || double.IsInfinity(parsed) || parsed < 0)
        {
            error = "必须为不小于 0 的数值";
            return false;
        }

        value = parsed;
        return true;
    }
}
