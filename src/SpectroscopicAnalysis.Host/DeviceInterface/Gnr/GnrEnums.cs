namespace SpectroscopicAnalysis.Host.DeviceInterface.Gnr;

/// <summary>流程类型 ID_CYCLE（协议表 1-1）。</summary>
public enum GnrCycleType
{
    /// <summary>0 未定义。</summary>
    Undefined = 0,

    /// <summary>1 分析（生产样品）。</summary>
    Analysis = 1,

    /// <summary>2 标准化。</summary>
    Standardization = 2,

    /// <summary>3 控样检查。</summary>
    ControlCheck = 3,
}

/// <summary>仪器状态 ID_STATUS（协议表 1-2；STATUS_REQUEST 轮询消费）。</summary>
public enum GnrInstrumentStatus
{
    /// <summary>0 无效。</summary>
    Invalid = 0,

    /// <summary>1 未就绪。</summary>
    NotReady = 1,

    /// <summary>2 就绪（等待放置样品）——激发结束也回到此状态。</summary>
    ReadyWaitingSample = 2,

    /// <summary>3 处理中（火花激发进行中）。</summary>
    Processing = 3,

    /// <summary>4 就绪，可开始新流程。</summary>
    ReadyNewCycle = 4,
}

/// <summary>火花激发错误信息 ERROR_INFO（协议表 1-3；STATUS_REQUEST 响应携带）。</summary>
public enum GnrSparkErrorInfo
{
    /// <summary>0 无效。</summary>
    Invalid = 0,

    /// <summary>1 无错误。</summary>
    NoError = 1,

    /// <summary>2 火花激发中断。</summary>
    SparkInterrupted = 2,

    /// <summary>3 火花异常。</summary>
    SparkAbnormal = 3,
}

/// <summary>CYCLE_START_REQUEST（110）响应 RESPONSE 取值（协议表 3.2）。</summary>
public enum GnrCycleStartResponse
{
    /// <summary>0 无效。</summary>
    Invalid = 0,

    /// <summary>1 OK（流程已接受）。</summary>
    Ok = 1,

    /// <summary>2 拒绝。</summary>
    Rejected = 2,

    /// <summary>3 未知 SAMPLECODE。</summary>
    UnknownSampleCode = 3,

    /// <summary>4 未知 METHOD_ID。</summary>
    UnknownMethodId = 4,

    /// <summary>5 未知 OFFSET_TYPE_ID。</summary>
    UnknownOffsetTypeId = 5,
}

/// <summary>SAMPLE_POSITIONED（120）响应 RESPONSE 取值（协议表 3.3：0 无效 / 1 OK / 2 错误）。</summary>
public enum GnrPositionedResponse
{
    /// <summary>0 无效。</summary>
    Invalid = 0,

    /// <summary>1 OK（开始火花激发）。</summary>
    Ok = 1,

    /// <summary>2 错误。</summary>
    Error = 2,
}

/// <summary>HOME_REQUEST（140）响应 RESPONSE 取值（协议表 3.4：0 未定义 / 1 OK / 2 错误）。</summary>
public enum GnrHomeResponse
{
    /// <summary>0 未定义。</summary>
    Undefined = 0,

    /// <summary>1 OK。</summary>
    Ok = 1,

    /// <summary>2 错误。</summary>
    Error = 2,
}

/// <summary>160/161 详细结果响应 OverallStatus 取值（协议 4.2/4.3：0 OK / 1 警告 / 2 失败）。</summary>
public enum GnrResultOverallStatus
{
    /// <summary>0 OK。</summary>
    Ok = 0,

    /// <summary>1 警告。</summary>
    Warning = 1,

    /// <summary>2 失败。</summary>
    Failed = 2,
}

/// <summary>元素浓度单位代码 Unit（协议 4.2）。</summary>
public enum GnrConcentrationUnit
{
    /// <summary>0 百分比（%）。</summary>
    Percent = 0,

    /// <summary>1 ppm。</summary>
    Ppm = 1,
}
