namespace SpectroscopicAnalysis.Host.DeviceInterface.Plc;

/// <summary>PLC 系统状态变化事件参数（MX1000.1，1=系统正常）。</summary>
public sealed class PlcSystemStatusEventArgs(bool isNormal) : EventArgs
{
    /// <summary>系统是否正常（MX1000.1 当前值）。</summary>
    public bool IsNormal { get; } = isNormal;
}

/// <summary>
/// PLC 系统状态读取（汇川 MX1000.1 线圈，1=系统正常；轮询 + 变化检测——Modbus 无订阅机制）。
/// </summary>
public interface IPlcSystemStatus
{
    /// <summary>读取当前系统状态（true=正常）。</summary>
    Task<bool> ReadSystemStatusAsync(CancellationToken ct);

    /// <summary>系统状态变化事件（轮询检测到变化后触发；可在任意线程触发，消费方自行经 IUiDispatcher 切换）。</summary>
    event EventHandler<PlcSystemStatusEventArgs>? SystemStatusChanged;
}
