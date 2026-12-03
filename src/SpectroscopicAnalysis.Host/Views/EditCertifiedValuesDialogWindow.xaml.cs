using System.ComponentModel;
using System.Windows;
using SpectroscopicAnalysis.Host.ViewModels;

namespace SpectroscopicAnalysis.Host.Views;

/// <summary>编辑/补录认证标准值弹窗（InitializeComponent + 纯视觉关窗行为；业务在 ViewModel/仓储，开发规范 3.3）。</summary>
public partial class EditCertifiedValuesDialogWindow : Window
{
    public EditCertifiedValuesDialogWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is CertifiedValueFormViewModel vm)
            {
                vm.PropertyChanged += VmOnPropertyChanged;
            }
        };
    }

    private void VmOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CertifiedValueFormViewModel.Confirmed)
            && sender is CertifiedValueFormViewModel)
        {
            Close();
        }
    }
}
