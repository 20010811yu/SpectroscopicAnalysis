using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpectroscopicAnalysis.Host.Data.Models;

namespace SpectroscopicAnalysis.Host.ViewModels;

/// <summary>标准值弹窗可选样品条目（具名公开属性供 ComboBox 绑定，规避命名元组反射失效）。</summary>
public sealed record CertifiedSampleOption(
    string SampleId,
    string DisplayName,
    string SampleTypeText,
    string AlloyTypeText,
    string? TwinHint);

/// <summary>
/// 编辑 / 补录认证标准值弹窗表单 ViewModel（纯表单状态与校验，不含 WPF 类型，开发规范 3.3）。
/// 支持两种模式：
/// 1) 编辑模式（IsEditMode=true）：锁定当前样品，回填现有标准值（含额外非标 10 元素防丢失）；
/// 2) 新增/补录模式（IsEditMode=false）：下拉选择已有 SCT 主样，切换时即时回填该样品现有标准值。
/// </summary>
public sealed partial class CertifiedValueFormViewModel : ObservableObject
{
    /// <summary>标准矩阵核心 10 元素顺序（Al + 9 合金/杂质元素，与样品注册及判定标准表一致）。</summary>
    public static readonly IReadOnlyList<string> CoreElements = new[]
    {
        "Al", "Si", "Fe", "Cu", "Mg", "Zn", "Mn", "Ti", "V", "Ga",
    };

    private readonly Func<string, IReadOnlyList<SctCertifiedValue>> _loadExisting;
    private readonly Func<string, IReadOnlyList<SctCertifiedValue>, Task<string?>> _submitAsync;
    private readonly Dictionary<string, string> _originalUnits = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>是否为编辑模式（true=锁定当前样品；false=新增/补录允许下拉选样）。</summary>
    public bool IsEditMode { get; }

    /// <summary>弹窗标题。</summary>
    public string DialogTitle => IsEditMode ? "编辑认证标准值" : "新增 / 补录认证标准值";

    /// <summary>可供选择的样品清单（编辑模式仅包含当前样品）。</summary>
    public IReadOnlyList<CertifiedSampleOption> SampleOptions { get; }

    /// <summary>是否存在可选样品（用于新增模式无可用 SCT 样品时的空态提示）。</summary>
    public bool HasSamples => SampleOptions.Count > 0;

    /// <summary>当前选中的样品。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedSampleId))]
    [NotifyPropertyChangedFor(nameof(SampleTypeText))]
    [NotifyPropertyChangedFor(nameof(AlloyTypeText))]
    [NotifyPropertyChangedFor(nameof(TwinHint))]
    private CertifiedSampleOption? _selectedSample;

    public string SelectedSampleId => SelectedSample?.SampleId ?? string.Empty;
    public string SampleTypeText => SelectedSample?.SampleTypeText ?? "—";
    public string AlloyTypeText => SelectedSample?.AlloyTypeText ?? "—";
    public string? TwinHint => SelectedSample?.TwinHint;

    /// <summary>元素标准值录入行（核心 10 元素在前；若该样品在库中存在额外元素则自动追加于末尾以防丢失）。</summary>
    public ObservableCollection<CertifiedValueInputRow> ElementValueInputs { get; } = new();

    [ObservableProperty]
    private string? _sampleError;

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

    public CertifiedValueFormViewModel(
        bool isEditMode,
        IReadOnlyList<CertifiedSampleOption> sampleOptions,
        CertifiedSampleOption? initialSample,
        Func<string, IReadOnlyList<SctCertifiedValue>> loadExisting,
        Func<string, IReadOnlyList<SctCertifiedValue>, Task<string?>> submitAsync)
    {
        IsEditMode = isEditMode;
        SampleOptions = sampleOptions;
        _loadExisting = loadExisting;
        _submitAsync = submitAsync;

        if (initialSample is not null)
        {
            _selectedSample = initialSample;
            LoadElementRows(initialSample.SampleId);
        }
        else
        {
            LoadElementRows(null);
        }
    }

    partial void OnSelectedSampleChanged(CertifiedSampleOption? value)
    {
        SampleError = null;
        SubmitError = null;
        LoadElementRows(value?.SampleId);
    }

    /// <summary>按当前样品加载/回填元素录入行（核心 10 元素固定顺序 + 库中已有额外元素保留）。</summary>
    private void LoadElementRows(string? sampleId)
    {
        ElementValueInputs.Clear();
        _originalUnits.Clear();

        var existingMap = new Dictionary<string, SctCertifiedValue>(StringComparer.OrdinalIgnoreCase);
        var extraItems = new List<SctCertifiedValue>();

        if (!string.IsNullOrWhiteSpace(sampleId))
        {
            var existing = _loadExisting(sampleId);
            var coreSet = new HashSet<string>(CoreElements, StringComparer.OrdinalIgnoreCase);
            foreach (var item in existing)
            {
                if (string.IsNullOrWhiteSpace(item.Element))
                {
                    continue;
                }

                existingMap[item.Element] = item;
                _originalUnits[item.Element] = string.IsNullOrWhiteSpace(item.Unit) ? "%" : item.Unit;
                if (!coreSet.Contains(item.Element))
                {
                    extraItems.Add(item);
                }
            }
        }

        foreach (var element in CoreElements)
        {
            var row = new CertifiedValueInputRow(element);
            if (existingMap.TryGetValue(element, out var item))
            {
                row.ValueText = item.CertifiedValue.ToString("0.####", CultureInfo.InvariantCulture);
                row.UncertaintyText = item.Uncertainty?.ToString("0.####", CultureInfo.InvariantCulture) ?? string.Empty;
            }
            ElementValueInputs.Add(row);
        }

        foreach (var extra in extraItems)
        {
            ElementValueInputs.Add(new CertifiedValueInputRow(extra.Element)
            {
                ValueText = extra.CertifiedValue.ToString("0.####", CultureInfo.InvariantCulture),
                UncertaintyText = extra.Uncertainty?.ToString("0.####", CultureInfo.InvariantCulture) ?? string.Empty,
            });
        }
    }

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private async Task ConfirmAsync()
    {
        if (IsSubmitting)
        {
            return;
        }

        SampleError = null;
        SubmitError = null;

        if (!TryBuildValues(out var sampleId, out var values))
        {
            return;
        }

        IsSubmitting = true;
        try
        {
            var submitError = await _submitAsync(sampleId, values);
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

    /// <summary>校验所有录入行并构建待写库的 SctCertifiedValue 集合。</summary>
    internal bool TryBuildValues(out string sampleId, out List<SctCertifiedValue> values)
    {
        sampleId = string.Empty;
        values = new List<SctCertifiedValue>();

        if (SelectedSample is null || string.IsNullOrWhiteSpace(SelectedSample.SampleId))
        {
            SampleError = HasSamples ? "请选择需要维护标准值的样品" : "暂无可维护标准值的 SCT 样品，请先注册样品";
            return false;
        }

        sampleId = SelectedSample.SampleId;
        var valid = true;

        foreach (var row in ElementValueInputs)
        {
            row.ValueError = null;
            row.UncertaintyError = null;

            var valBlank = string.IsNullOrWhiteSpace(row.ValueText);
            var uncBlank = string.IsNullOrWhiteSpace(row.UncertaintyText);
            if (valBlank && uncBlank)
            {
                continue;
            }

            double parsedValue = 0;
            if (valBlank)
            {
                row.ValueError = "填写不确定度时须先填标准值";
                valid = false;
            }
            else if (!double.TryParse(row.ValueText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsedValue)
                     || double.IsNaN(parsedValue) || double.IsInfinity(parsedValue)
                     || parsedValue <= 0 || parsedValue > 100)
            {
                row.ValueError = "须为 0~100 之间的数值";
                valid = false;
            }

            double? parsedUncertainty = null;
            if (!uncBlank)
            {
                if (!double.TryParse(row.UncertaintyText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var u)
                    || double.IsNaN(u) || double.IsInfinity(u) || u < 0)
                {
                    row.UncertaintyError = "须为 ≥ 0 的数值";
                    valid = false;
                }
                else
                {
                    parsedUncertainty = u;
                }
            }

            if (valid && !valBlank)
            {
                var unit = _originalUnits.TryGetValue(row.Element, out var existingUnit) ? existingUnit : "%";
                values.Add(new SctCertifiedValue
                {
                    SampleId = sampleId,
                    Element = row.Element,
                    CertifiedValue = parsedValue,
                    Unit = unit,
                    Uncertainty = parsedUncertainty,
                });
            }
        }

        if (!valid)
        {
            return false;
        }

        if (values.Count == 0)
        {
            SubmitError = "请至少填写一项元素标准值；如需清空全部标准值，请使用列表「删除」按钮。";
            return false;
        }

        return true;
    }
}
