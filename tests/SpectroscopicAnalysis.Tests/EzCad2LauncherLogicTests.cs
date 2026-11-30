using SpectroscopicAnalysis.Host.Vision;

namespace SpectroscopicAnalysis.Tests;

/// <summary>
/// EzCad2 初始离线兜底报警判定用例（纯函数表驱动；掉线报警链路 9003/9004 见开发规范 11.1）。
/// </summary>
public class EzCad2LauncherLogicTests
{
    [Theory]
    [InlineData(true, false, false, false, false, false, false)]   // 进程存活：不报
    [InlineData(false, true, false, false, false, false, false)]   // 曾在线：走 SetOnline 状态变化报警，不报
    [InlineData(false, false, false, false, false, false, true)]   // 初始离线首次：报
    [InlineData(false, false, false, false, false, true, false)]   // 初始离线已报过：不重复报
    [InlineData(false, false, true, false, false, false, false)]   // 主动关机：不报
    [InlineData(false, false, false, true, false, false, false)]   // 工程切换中：不报
    [InlineData(false, false, false, false, true, false, false)]   // 跳过自动启动（已报 9003）：不报
    public void 初始离线兜底判定_各组合(bool alive, bool everOnline, bool shuttingDown, bool switching, bool suppress, bool alreadyReported, bool expected)
    {
        var actual = EzCad2Launcher.ShouldReportInitialOffline(alive, everOnline, shuttingDown, switching, suppress, alreadyReported);
        Assert.Equal(expected, actual);
    }
}
