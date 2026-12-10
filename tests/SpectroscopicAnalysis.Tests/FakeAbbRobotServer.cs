using SpectroscopicAnalysis.Host.DeviceInterface.Abb;

namespace SpectroscopicAnalysis.Tests;

/// <summary>
/// ABB 机器人 TCP 服务端 Fake：内存记录下发报文，手动触发连接与上报事件（仿 FakeGnrOesClient 模式）。
/// </summary>
public sealed class FakeAbbRobotServer : IAbbRobotServer
{
    /// <summary>是否已接入（测试直接赋值模拟机器人接入/断开）。</summary>
    public bool Connected { get; set; }

    /// <summary>SendAsync 后一律抛此异常（未接入/通信失败路径用）。</summary>
    public Func<Exception>? SendError { get; set; }

    /// <summary>历史下发报文（按发送顺序）。</summary>
    public List<AbbMessage> SentMessages { get; } = [];

    /// <summary>历史原文直发内容（按发送顺序）。</summary>
    public List<string> SentRawLines { get; } = [];

    public Task SendAsync(AbbMessage message, CancellationToken ct)
    {
        // 与真实现同语义：未接入即抛（错误码 4016 文本由真实现携带，Fake 只模拟异常路径）
        if (!Connected)
        {
            throw new InvalidOperationException("机器人未接入，无法下发");
        }

        if (SendError is { } factory)
        {
            throw factory();
        }

        SentMessages.Add(message);
        return Task.CompletedTask;
    }

    public Task SendRawAsync(string line, CancellationToken ct)
    {
        // 与真实现同语义：未接入即抛
        if (!Connected)
        {
            throw new InvalidOperationException("机器人未接入，无法原文下发");
        }

        if (SendError is { } factory)
        {
            throw factory();
        }

        SentRawLines.Add(line);
        return Task.CompletedTask;
    }

    public bool IsRobotConnected => Connected;

    /// <summary>手动触发连接状态变化事件（模拟机器人接入/断开）。</summary>
    public void TriggerConnectionChanged(bool connected) =>
        ConnectionChanged?.Invoke(this, new AbbConnectionEventArgs(connected));

    /// <summary>手动触发收到报文事件（模拟机器人 100–103 上报）。</summary>
    public void TriggerMessageReceived(AbbMessage message) =>
        MessageReceived?.Invoke(this, new AbbMessageReceivedEventArgs(message));

    /// <summary>手动触发原文行事件（模拟机器人发来任意文本行）。</summary>
    public void TriggerRawLineReceived(string line) =>
        RawLineReceived?.Invoke(this, new AbbRawLineReceivedEventArgs(line));

    public event EventHandler<AbbConnectionEventArgs>? ConnectionChanged;

    public event EventHandler<AbbMessageReceivedEventArgs>? MessageReceived;

    public event EventHandler<AbbRawLineReceivedEventArgs>? RawLineReceived;
}
