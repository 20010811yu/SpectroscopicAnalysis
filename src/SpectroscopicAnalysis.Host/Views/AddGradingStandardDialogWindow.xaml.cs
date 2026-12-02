using System.ComponentModel;
using System.Windows;
using SpectroscopicAnalysis.Host.ViewModels;

namespace SpectroscopicAnalysis.Host.Views;

/// <summary>新增判定标准弹窗（InitializeComponent + 纯视觉关窗行为；业务在 ViewModel/仓储，开发规范 3.3）。</summary>
public partial class AddGradingStandardDialogWindow : Window
{
    public AddGradingStandardDialogWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is GradingStandardFormViewModel vm)
            {
                vm.PropertyChanged += VmOnPropertyChanged;
            }
        };
    }

    private void VmOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GradingStandardFormViewModel.Confirmed)
            && sender is GradingStandardFormViewModel)
        {
            Close();
        }
    }
}
