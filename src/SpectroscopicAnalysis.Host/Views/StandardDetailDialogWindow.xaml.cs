using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using SpectroscopicAnalysis.Host.ViewModels;

namespace SpectroscopicAnalysis.Host.Views;

/// <summary>标准详情弹窗（InitializeComponent + 纯视觉行为：VM 关闭命令后关窗，业务在 StandardGradeLookup——开发规范 3.3）。</summary>
public partial class StandardDetailDialogWindow : Window
{
    /// <summary>Win32 窗口样式位：WS_MINIMIZEBOX（最小化按钮/点击标题栏最小化）。</summary>
    private const int GwlStyle = -16;
    private const long WsMinimizeBox = 0x00020000;

    [DllImport("user32.dll")]
    private static extern long GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern long SetWindowLong(IntPtr hWnd, int nIndex, long dwNewLong);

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

    /// <summary>
    /// 禁用最小化（保留拖拽缩放）：owned 窗口最小化时不进任务栏，而是缩成小标题条挂在所有者窗口左下角，
    /// 视觉上像"弹窗丢失"；查看类模态弹窗无需最小化，经 Win32 样式位去掉最小化能力（WPF 无直接 API）。
    /// </summary>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        SetWindowLong(hwnd, GwlStyle, GetWindowLong(hwnd, GwlStyle) & ~WsMinimizeBox);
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
