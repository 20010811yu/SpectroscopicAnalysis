namespace SpectroscopicAnalysis.Host.DeviceInterface;

/// <summary>TCP 连通性测试结果（设置页"测试连接"按钮回传；不进报警错误链——用户主动探测行为）。</summary>
public sealed record ConnectionTestResult(bool Success, string Message, int ElapsedMs);

/// <summary>
/// 设备 TCP 连通性测试抽象（设备无关：仅探测 host:port 可建连，PLC 与机器人配置模块共用；
/// 带 TimeoutMs 超时上限——AGENTS 规则 5"所有设备通信调用必须带超时"同样适用于手动测试）。
/// </summary>
public interface IConnectionTester
{
    /// <summary>探测 host:port TCP 建连；返回成功/失败、中文结果描述与耗时（毫秒）。</summary>
    Task<ConnectionTestResult> TestTcpAsync(string host, int port, int timeoutMs, CancellationToken ct);

    /// <summary>
    /// 探测本机 port 是否可绑定监听（TCP 服务端模式用：验证端口未被占用）；
    /// 探测完毕立即释放监听，返回成功/失败与中文描述。
    /// </summary>
    Task<ConnectionTestResult> TestTcpListenerAsync(int port, CancellationToken ct);
}
