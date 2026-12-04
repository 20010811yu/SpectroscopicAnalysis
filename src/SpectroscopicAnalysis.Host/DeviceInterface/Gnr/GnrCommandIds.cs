namespace SpectroscopicAnalysis.Host.DeviceInterface.Gnr;

/// <summary>
/// GNR OES 自动化通信协议命令号常量（单一来源，类比 PlcAddressTable）。
/// 依据《GNR OES 自动化通信协议编程接口定义 v1.3 正式版》（docs/references/）命令总览表 2-1；
/// 禁止在代码其他位置写数字命令号 magic number。
/// </summary>
public static class GnrCommandIds
{
    /// <summary>100 STATUS_REQUEST：查询仪器状态（兼作通信心跳，建议固定周期轮询）。</summary>
    public const int StatusRequest = 100;

    /// <summary>110 CYCLE_START_REQUEST：启动分析/标准化/控样检查流程（方法 ID 随命令下发）。</summary>
    public const int CycleStartRequest = 110;

    /// <summary>120 SAMPLE_POSITIONED：通知样品已放置到激发位置，仪器开始火花激发。</summary>
    public const int SamplePositioned = 120;

    /// <summary>[Deprecated] 130 RESULT_REQUEST 已废弃：概要结果由 160/161 替代，激发结束判断用 100 轮询。</summary>
    [Obsolete("130 已废弃（v1.3 附录 A），分析结果用 AnalysisDataRequest(160)，标准化结果用 StdDataRequest(161)")]
    public const int ResultRequest = 130;

    /// <summary>140 HOME_REQUEST：复位光谱仪，中止当前流程并准备接受新流程。</summary>
    public const int HomeRequest = 140;

    /// <summary>150 METHOD_INFO_REQUEST（扩展）：获取可用方法、标样列表、元素明细与标准化时间。</summary>
    public const int MethodInfoRequest = 150;

    /// <summary>160 RESULT_ANALYSIS_DATA_REQUEST（扩展）：获取详细分析数据（最终浓度 + 各火花点原始数据）。</summary>
    public const int AnalysisDataRequest = 160;

    /// <summary>161 RESULT_STD_DATA_REQUEST（扩展）：获取详细标准化数据（参考/实测强度 + 各火花点原始强度）。</summary>
    public const int StdDataRequest = 161;
}
