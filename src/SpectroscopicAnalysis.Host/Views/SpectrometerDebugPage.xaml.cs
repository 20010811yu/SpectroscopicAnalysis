using System.Windows.Controls;

namespace SpectroscopicAnalysis.Host.Views;

/// <summary>
/// 调试页（光谱仪调试面板）；code-behind 仅初始化组件，业务逻辑全部在 SpectrometerDebugViewModel。
/// </summary>
public partial class SpectrometerDebugPage : UserControl
{
    /// <summary>构造（仅 InitializeComponent；数据上下文由页面承载机制注入 VM）。</summary>
    public SpectrometerDebugPage()
    {
        InitializeComponent();
    }
}
