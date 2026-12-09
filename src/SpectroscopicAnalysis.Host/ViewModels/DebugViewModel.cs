using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SpectroscopicAnalysis.Host.ViewModels;

/// <summary>
/// 调试页容器：顶部设备切换（光谱仪 / 机器人），SelectedPanel 指向当前子面板 VM，
/// 视图经 App.xaml 隐式 DataTemplate 映射到对应子页面。VM 不持有 WPF 类型（开发规范 3.3）。
/// </summary>
public sealed partial class DebugViewModel : ObservableObject
{
    /// <summary>光谱仪调试面板（GNR）。</summary>
    public SpectrometerDebugViewModel Spectrometer { get; }

    /// <summary>机器人调试面板（ABB）。</summary>
    public AbbRobotDebugViewModel Robot { get; }

    /// <summary>当前显示的子面板 VM（默认光谱仪）。</summary>
    [ObservableProperty]
    private ObservableObject _selectedPanel;

    public DebugViewModel(SpectrometerDebugViewModel spectrometer, AbbRobotDebugViewModel robot)
    {
        Spectrometer = spectrometer;
        Robot = robot;
        _selectedPanel = spectrometer;
    }

    /// <summary>当前是否为光谱仪面板（切换按钮高亮数据源）。</summary>
    public bool IsSpectrometerSelected => ReferenceEquals(SelectedPanel, Spectrometer);

    /// <summary>当前是否为机器人面板（切换按钮高亮数据源）。</summary>
    public bool IsRobotSelected => ReferenceEquals(SelectedPanel, Robot);

    partial void OnSelectedPanelChanged(ObservableObject value)
    {
        OnPropertyChanged(nameof(IsSpectrometerSelected));
        OnPropertyChanged(nameof(IsRobotSelected));
    }

    /// <summary>切换到光谱仪调试面板。</summary>
    [RelayCommand]
    private void ShowSpectrometer() => SelectedPanel = Spectrometer;

    /// <summary>切换到机器人调试面板。</summary>
    [RelayCommand]
    private void ShowRobot() => SelectedPanel = Robot;
}
