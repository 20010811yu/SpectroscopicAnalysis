namespace SpectroscopicAnalysis.Host.DeviceInterface.Abb;

/// <summary>
/// ABB 机器人通信命令号单一来源（换行分帧 JSON；与 GNR 协议风格对齐）。
/// <b>命令号为占位草案，最终指令集以机器人侧 RAPID 程序联调确认为准</b>——新增/调整先在本表登记再使用。
/// 方向约定：机器人→上位机为上报（Report），上位机→机器人为下发（Dispatch）。
/// </summary>
public static class AbbCommandIds
{
    // —— 机器人 → 上位机（上报） ——
    /// <summary>100 机器人状态上报（运行模式/任务号/位姿摘要；兼作机器人侧存活心跳）。</summary>
    public const int StatusReport = 100;

    /// <summary>101 任务完成上报（任务号 + 执行结果）。</summary>
    public const int TaskFinishedReport = 101;

    /// <summary>102 测高结果上报（任务号 + 测得厚度）。</summary>
    public const int HeightMeasuredReport = 102;

    // —— 上位机 → 机器人（下发） ——
    /// <summary>200 任务下发（任务号/类型 1生产 2标准化 3检查样 + 样品编号 + 抓取高度）。</summary>
    public const int TaskDispatch = 200;

    /// <summary>201 测高指令下发（任务号 + 样品编号）。</summary>
    public const int MeasureHeightDispatch = 201;

    /// <summary>202 任务取消下发（任务号）。</summary>
    public const int TaskCancelDispatch = 202;
}
