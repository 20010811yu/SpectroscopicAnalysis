namespace SpectroscopicAnalysis.Host.DeviceInterface.Gnr;

/// <summary>
/// GNR OES 自动化通信协议客户端抽象（协议 v1.3：TCP/IP Socket + JSON UTF-8，OES 为服务器、上位机为客户端）。
/// 抽象只表达协议命令语义，不泄漏 TCP/JSON 细节（AGENTS 规则 2：设备接口必须可替换）。
/// 每个方法对应一次「请求 → 响应」成对交互；超时与重试上限由实现按集中配置执行（AGENTS 规则 5）。
/// </summary>
public interface IGnrOesClient : IDisposable
{
    /// <summary>建立与 OES 的 TCP 连接（已连接则幂等返回）。失败抛业务异常（错误码 4010）。</summary>
    Task ConnectAsync(CancellationToken ct);

    /// <summary>是否已建立 TCP 连接。</summary>
    bool IsConnected { get; }

    /// <summary>100 STATUS_REQUEST：查询仪器状态（固定周期轮询，兼作通信心跳）。</summary>
    Task<GnrStatusResponse> GetStatusAsync(CancellationToken ct);

    /// <summary>110 CYCLE_START_REQUEST：启动分析/标准化/控样检查流程（方法 ID 随命令下发）。</summary>
    Task<GnrCycleStartResponseMessage> StartCycleAsync(GnrCycleStartRequest request, CancellationToken ct);

    /// <summary>120 SAMPLE_POSITIONED：通知样品已放置到激发位置，仪器开始火花激发。</summary>
    Task<GnrSamplePositionedResponse> NotifySamplePositionedAsync(GnrSamplePositionedRequest request, CancellationToken ct);

    /// <summary>140 HOME_REQUEST：复位光谱仪，中止当前流程。</summary>
    Task<GnrHomeResponseMessage> HomeAsync(CancellationToken ct);

    /// <summary>150 METHOD_INFO_REQUEST（扩展）：获取可用方法、标样列表、元素明细与标准化时间。</summary>
    Task<GnrMethodInfoResponse> GetMethodInfoAsync(CancellationToken ct);

    /// <summary>160 RESULT_ANALYSIS_DATA_REQUEST（扩展）：获取详细分析数据（激发全部完成后调用）。</summary>
    Task<GnrAnalysisDataResponse> GetAnalysisResultAsync(string sampleCode, CancellationToken ct);

    /// <summary>161 RESULT_STD_DATA_REQUEST（扩展）：获取详细标准化数据（标准化激发结束后调用）。</summary>
    Task<GnrStdDataResponse> GetStdResultAsync(string sampleCode, CancellationToken ct);
}
