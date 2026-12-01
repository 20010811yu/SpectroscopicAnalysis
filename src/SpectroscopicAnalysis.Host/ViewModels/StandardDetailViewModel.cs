using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpectroscopicAnalysis.Host.Correction;

namespace SpectroscopicAnalysis.Host.ViewModels;

/// <summary>
/// 标准详情弹窗 ViewModel（生产样详情"标准详情"按钮弹出；展示判定该牌号的各项标准限值）。
/// 纯展示状态 + 关闭命令；数据由 StandardGradeLookup 构建（VM 不依赖 Correction 之外的服务与窗口）。
/// </summary>
public sealed partial class StandardDetailViewModel : ObservableObject
{
    /// <summary>弹窗标题（"标准详情：纯铝-Al99.70（GB/T 1196-2023）"）。</summary>
    public string Title { get; }

    /// <summary>未录入提示（限值未录入时红字说明；null=已录入正常展示限值表）。</summary>
    public string? NotEnteredHint { get; }

    /// <summary>标准限值行（项目/限值/备注三列只读表）。</summary>
    public IReadOnlyList<StandardGradeLookup.StandardLimitRow> Rows { get; }

    /// <summary>弹窗宿主据此关闭窗口（true=用户点击关闭；仿 SampleRegisterFormViewModel.Confirmed 通知关窗模式）。</summary>
    private bool _closed;

    public bool Closed
    {
        get => _closed;
        private set
        {
            _closed = value;
            OnPropertyChanged();    // CommunityToolkit：按调用方成员名通知
        }
    }

    public StandardDetailViewModel(string title, string? notEnteredHint, IReadOnlyList<StandardGradeLookup.StandardLimitRow> rows)
    {
        Title = title;
        NotEnteredHint = notEnteredHint;
        Rows = rows;
    }

    /// <summary>关闭弹窗（弹窗宿主监听 Closed 事件关窗，不做任何写入）。</summary>
    [RelayCommand]
    private void Close() => Closed = true;
}
