using System.ComponentModel;
using System.Windows;
using SpectroscopicAnalysis.Host.ViewModels;

namespace SpectroscopicAnalysis.Host.Views;

/// <summary>标准详情弹窗（InitializeComponent + 纯视觉行为：VM 关闭命令后关窗，业务在 StandardGradeLookup——开发规范 3.3）。</summary>
public partial class StandardDetailDialogWindow : Window
{
    public StandardDetailDialogWindow()
    {
        InitializeComponent();
        // 展示 VM 的 Closed=true（用户点击关闭）后关闭窗口（纯视觉关闭行为，不承载业务）
        DataContextChanged += (_, _) =>
        {
            if (DataContext is StandardDetailViewModel vm)
            {
                vm.PropertyChanged += VmOnPropertyChanged;
            }
        };
    }

    /// <summary>展示 VM 的 Closed 变化即关窗（true=用户点击关闭）。</summary>
    private void VmOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StandardDetailViewModel.Closed)
            && sender is StandardDetailViewModel)
        {
            Close();
        }
    }
}
