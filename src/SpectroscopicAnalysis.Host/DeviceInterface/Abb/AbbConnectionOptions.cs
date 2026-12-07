using SpectroscopicAnalysis.Host.LoggingAlarm;

namespace SpectroscopicAnalysis.Host.DeviceInterface.Abb;

/// <summary>
/// ABB 机器人直连集中配置（TCP/IP Socket：上位机作 TCP 服务端监听，机器人侧 RAPID SocketConnect 主动接入；
/// 换行分帧 JSON 文本报文；AGENTS 规则 5：超时与重试上限取集中配置）。
/// appsettings.json "Abb" 节绑定（Bind + 单例 POCO，与 GnrConnectionOptions 同模式）。
/// </summary>
public sealed class AbbConnectionOptions
{
    /// <summary>TCP 服务端监听地址（0.0.0.0 表示监听所有网卡；机器人接入需要跨网卡时用此默认）。</summary>
    public string Host { get; set; } = "0.0.0.0";

    /// <summary>RAPID SocketServer 监听端口（占位，待现场确认）。</summary>
    public int Port { get; set; } = 9100;

    /// <summary>建立 TCP 连接超时（毫秒）。</summary>
    public int ConnectTimeoutMs { get; set; } = 3_000;

    /// <summary>单次命令请求-响应超时（毫秒）。</summary>
    public int ReadWriteTimeoutMs { get; set; } = 5_000;

    /// <summary>通信失败重试上限（耗尽走报警链路，不自动无限重试）。</summary>
    public int RetryCount { get; set; } = 3;

    /// <summary>连接中断后重连间隔（毫秒）。</summary>
    public int ReconnectIntervalMs { get; set; } = 5_000;

    /// <summary>状态轮询周期（毫秒；轮询 + 变化检测，与 PLC 状态获取口径一致）。</summary>
    public int PollIntervalMs { get; set; } = 1_000;

    /// <summary>
    /// 快速失败校验（启动与设置保存时调用）：端口/超时/重试越界抛 <see cref="InvalidOperationException"/>
    /// （携带错误码 <see cref="ErrorCodes.AbbConnectionConfigInvalid"/>，"Abb" 前缀标明配置节上下文）。
    /// </summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Host))
            Throw("Host 不能为空");
        if (Port is < 1 or > 65535)
            Throw($"Port 越界（{Port}，须 1–65535）");
        if (ConnectTimeoutMs <= 0)
            Throw($"ConnectTimeoutMs 须 >0（当前 {ConnectTimeoutMs}）");
        if (ReadWriteTimeoutMs <= 0)
            Throw($"ReadWriteTimeoutMs 须 >0（当前 {ReadWriteTimeoutMs}）");
        if (RetryCount < 1)
            Throw($"RetryCount 须 ≥1（当前 {RetryCount}）");
        if (ReconnectIntervalMs <= 0)
            Throw($"ReconnectIntervalMs 须 >0（当前 {ReconnectIntervalMs}）");
        if (PollIntervalMs <= 0)
            Throw($"PollIntervalMs 须 >0（当前 {PollIntervalMs}）");

        void Throw(string detail) =>
            throw new InvalidOperationException(
                $"[{ErrorCodes.AbbConnectionConfigInvalid}] ABB 连接配置非法：{detail}（appsettings.json \"Abb\" 节）");
    }
}
