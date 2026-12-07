namespace SpectroscopicAnalysis.Host.DeviceInterface.Settings;

/// <summary>
/// 设备连接配置读写服务（MVVM 分层：设置页 ViewModel 不做文件 I/O，经本接口读写校验）。
/// 职责：读取当前生效配置 → 校验 → 写回 appsettings.json 对应节 → 热更新 DI 中已注册的 Options 单例。
/// </summary>
public interface IDeviceSettingsService
{
    /// <summary>读取当前生效的 PLC 连接配置（Options 单例快照；调用方可自由修改，不影响运行值）。</summary>
    PlcConnectionOptions GetPlcOptions();

    /// <summary>读取当前生效的 ABB 机器人连接配置（Options 单例快照）。</summary>
    Abb.AbbConnectionOptions GetAbbOptions();

    /// <summary>读取当前生效的 GNR 光谱仪连接配置（Options 单例快照；调用方可自由修改，不影响运行值）。</summary>
    Gnr.GnrConnectionOptions GetGnrOptions();

    /// <summary>
    /// 保存 GNR 光谱仪连接配置：先校验（非法抛带错误码的 InvalidOperationException，不落盘不改运行值），
    /// 通过后写回 appsettings.json "Gnr" 节并热更新 Options 单例。
    /// 注意：Host/Port 类连接参数热更新只影响后续新建连接，已建立的连接需重启程序生效（UI 已标注）。
    /// </summary>
    Task SaveGnrAsync(Gnr.GnrConnectionOptions gnr, CancellationToken ct);

    /// <summary>
    /// 保存设备连接配置：先校验（非法抛带错误码的 InvalidOperationException，不落盘不改运行值），
    /// 通过后写回 appsettings.json "Plc"/"Abb" 节并热更新 Options 单例。
    /// 注意：Host/Port 类连接参数热更新只影响后续新建连接，已建立的连接需重启程序生效（UI 已标注）。
    /// </summary>
    Task SaveAsync(PlcConnectionOptions plc, Abb.AbbConnectionOptions abb, CancellationToken ct);
}
