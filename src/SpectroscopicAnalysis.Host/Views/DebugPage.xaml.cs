using System.Windows.Controls;

namespace SpectroscopicAnalysis.Host.Views;

/// <summary>调试页外壳（code-behind 仅 InitializeComponent，切换逻辑在 DebugViewModel）。</summary>
public partial class DebugPage : UserControl
{
    public DebugPage()
    {
        InitializeComponent();
    }
}
