using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpectroscopicAnalysis.Host.DeviceInterface.Abb;
using SpectroscopicAnalysis.Host.DeviceInterface.Settings;
using SpectroscopicAnalysis.Host.Ui;

namespace SpectroscopicAnalysis.Host.ViewModels;

/// <summary>
/// 调试页·机器人调试面板（ABB 机器人直连 TCP 服务端联调入口，协议见 docs/ABB机器人通信协议.md）。
/// 职责：连接配置（测试连接=配置校验/保存热更新）+ 手动命令（200/201/202 基础收发与自定义 JSON 直发、原文直发）
/// + 收发报文监控（100–103 上报展示）。设备交互经 IAbbRobotServer/IDeviceSettingsService 接口，
/// VM 不持有 WPF 类型（开发规范 3.3），异常统一写 LastError 展示不吞异常。
/// </summary>
public sealed partial class AbbRobotDebugViewModel : ObservableObject
{
    private readonly IAbbRobotServer _abbServer;
    private readonly IDeviceSettingsService _settingsService;
    private readonly IUiDispatcher _ui;

    public AbbRobotDebugViewModel(IAbbRobotServer abbServer, IDeviceSettingsService settingsService,
        AbbConnectionOptions abbOptions, IUiDispatcher ui)
    {
        _abbServer = abbServer;
        _settingsService = settingsService;
        _ui = ui;

        // 服务端事件可在任意线程触发（机器人接入/断开、上报），统一经 IUiDispatcher 切回
        _abbServer.ConnectionChanged += (_, e) => _ui.Invoke(() => IsRobotConnected = e.Connected);
        _abbServer.RawLineReceived += (_, e) => _ui.Invoke(() =>
            ReceivedText += $"[{DateTime.Now:HH:mm:ss}] 收：{e.Line}\r\n");
        _abbServer.MessageReceived += (_, e) => _ui.Invoke(() =>
        {
            LastReceivedJson = e.Message.ToLine();
            LastMessageTime = DateTime.Now.ToString("HH:mm:ss");
        });

        ReloadFromOptions();
        _selectedCommand = CommandOptions[0]; // 默认 200 任务下发（构造期直接赋值，随后手动刷新预览）
        RefreshPayloadPreview();
    }

    // ===== 连接状态（服务端监听 + 机器人接入） =====

    /// <summary>机器人是否已接入（TCP 连接活跃；初始取当前值，随 ConnectionChanged 事件刷新）。</summary>
    [ObservableProperty]
    private bool _isRobotConnected;

    /// <summary>接入状态中文文本。</summary>
    public string ConnectionText => IsRobotConnected ? "已接入" : "未接入";

    /// <summary>监听地址文本（来自配置快照，只读展示）。</summary>
    public string ListenAddressText => $"{AbbHost}:{AbbPort}";

    /// <summary>最近一次收到机器人报文的时间（HH:mm:ss；null=尚未收到）。</summary>
    [ObservableProperty]
    private string? _lastMessageTime;

    partial void OnIsRobotConnectedChanged(bool value) => OnPropertyChanged(nameof(ConnectionText));

    // ===== 连接配置（appsettings.json "Abb" 节字段，保存热更新） =====

    /// <summary>TCP 服务端监听地址（0.0.0.0=监听所有网卡）。</summary>
    [ObservableProperty]
    private string _abbHost = string.Empty;

    /// <summary>TCP 服务端监听端口。</summary>
    [ObservableProperty]
    private int _abbPort;

    /// <summary>建立 TCP 连接超时（毫秒；服务端模式当前未使用，保留设置页完整性）。</summary>
    [ObservableProperty]
    private int _abbConnectTimeoutMs;

    /// <summary>单次收发超时（毫秒）。</summary>
    [ObservableProperty]
    private int _abbReadWriteTimeoutMs;

    /// <summary>通信失败重试上限。</summary>
    [ObservableProperty]
    private int _abbRetryCount;

    /// <summary>连接中断后重新监听间隔（毫秒）。</summary>
    [ObservableProperty]
    private int _abbReconnectIntervalMs;

    /// <summary>状态轮询周期（毫秒；机器人状态经上报推送，本值保留后续轮询场景）。</summary>
    [ObservableProperty]
    private int _abbPollIntervalMs;

    /// <summary>测试连接结果文本（null 隐藏）。</summary>
    [ObservableProperty]
    private string? _abbTestStatus;

    /// <summary>保存结果文本（成功时显示，null 隐藏）。</summary>
    [ObservableProperty]
    private string? _abbSaveStatus;

    /// <summary>保存/命令失败红字提示（null 隐藏）。</summary>
    [ObservableProperty]
    private string? _lastError;

    /// <summary>测试连接时向客户端（机器人）原文下发的内容。</summary>
    [ObservableProperty]
    private string _testSendText = string.Empty;

    /// <summary>接收客户端（机器人）数据显示区（原文行 + 时间戳，持续追加）。</summary>
    [ObservableProperty]
    private string _receivedText = string.Empty;

    /// <summary>任一操作执行中标志（按钮统一禁用，防重入）。</summary>
    [ObservableProperty]
    private bool _isBusy;

    /// <summary>IsBusy 反向绑定（按钮 IsEnabled 用）。</summary>
    public bool IsNotBusy => !IsBusy;

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(IsNotBusy));

    partial void OnAbbHostChanged(string value) => OnPropertyChanged(nameof(ListenAddressText));

    partial void OnAbbPortChanged(int value) => OnPropertyChanged(nameof(ListenAddressText));

    /// <summary>从 Options 单例快照填充配置表单（构造与保存成功后调用）。</summary>
    private void ReloadFromOptions()
    {
        var abb = _settingsService.GetAbbOptions();
        AbbHost = abb.Host;
        AbbPort = abb.Port;
        AbbConnectTimeoutMs = abb.ConnectTimeoutMs;
        AbbReadWriteTimeoutMs = abb.ReadWriteTimeoutMs;
        AbbRetryCount = abb.RetryCount;
        AbbReconnectIntervalMs = abb.ReconnectIntervalMs;
        AbbPollIntervalMs = abb.PollIntervalMs;
        IsRobotConnected = _abbServer.IsRobotConnected;
    }

    /// <summary>收集配置表单为 Options 对象（交由设置服务校验与写回）。</summary>
    private AbbConnectionOptions CollectAbb() => new()
    {
        Host = AbbHost,
        Port = AbbPort,
        ConnectTimeoutMs = AbbConnectTimeoutMs,
        ReadWriteTimeoutMs = AbbReadWriteTimeoutMs,
        RetryCount = AbbRetryCount,
        ReconnectIntervalMs = AbbReconnectIntervalMs,
        PollIntervalMs = AbbPollIntervalMs,
    };

    /// <summary>
    /// 测试连接：配置校验快速失败（4015）+ 当前接入状态展示；机器人已接入时将测试发送内容原文下发。
    /// 服务端模式<b>不做真实 TCP 拨号</b>——测试客户端会被 AbbRobotServer 当作机器人接入，污染单连接状态。
    /// </summary>
    [RelayCommand]
    private async Task TestAbbConnectionAsync(CancellationToken ct)
    {
        AbbTestStatus = null;
        LastError = null;
        try
        {
            CollectAbb().Validate();
            var baseStatus = $"配置校验通过；服务端监听 {ListenAddressText}，机器人{ConnectionText}";
            if (!IsRobotConnected)
            {
                AbbTestStatus = baseStatus;
                return;
            }

            var line = TestSendText.ReplaceLineEndings("").Trim();
            if (line.Length == 0)
            {
                AbbTestStatus = baseStatus + "；未接入发送内容，跳过下发";
                return;
            }

            await _abbServer.SendRawAsync(line, ct);
            ReceivedText += $"[{DateTime.Now:HH:mm:ss}] 发：{line}\r\n";
            AbbTestStatus = baseStatus + $"；已原文下发：{line}";
        }
        catch (Exception ex)
        {
            LastError = $"测试连接失败：{ex.Message}";
        }
    }

    /// <summary>保存连接配置（PLC 节原样传回，接口双节写回；校验失败就地红字提示不落盘；成功热更新）。</summary>
    [RelayCommand]
    private async Task SaveAbbAsync(CancellationToken ct)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        AbbSaveStatus = null;
        LastError = null;
        try
        {
            await _settingsService.SaveAsync(_settingsService.GetPlcOptions(), CollectAbb(), ct);
            AbbSaveStatus = "已保存（监听地址/端口在下一次重新监听时生效）";
            ReloadFromOptions();
        }
        catch (Exception ex)
        {
            LastError = $"保存失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ===== 手动命令（200/201/202 基础收发） =====

    /// <summary>手动命令选项（命令号 + 中文标签；协议命令号为占位草案，联调确认后以 AbbCommandIds 为准）。</summary>
    public sealed record AbbCommandOption(int Id, string Label);

    /// <summary>手动命令下拉数据源。</summary>
    public IReadOnlyList<AbbCommandOption> CommandOptions { get; } =
    [
        new(AbbCommandIds.TaskDispatch, "200 · 任务下发"),
        new(AbbCommandIds.MeasureHeightDispatch, "201 · 测高指令"),
        new(AbbCommandIds.TaskCancelDispatch, "202 · 任务取消"),
    ];

    /// <summary>当前选中命令（构造中默认 200 任务下发）。</summary>
    [ObservableProperty]
    private AbbCommandOption _selectedCommand;

    /// <summary>任务号（200/201/202 共用；幂等键）。</summary>
    [ObservableProperty]
    private string _taskId = string.Empty;

    /// <summary>样品编号（200/201 用）。</summary>
    [ObservableProperty]
    private string _sampleId = string.Empty;

    /// <summary>取消原因（202 用：OVERRANGE/ESTOP/MANUAL/TIMEOUT）。</summary>
    [ObservableProperty]
    private string _cancelReason = "MANUAL";

    /// <summary>负载 JSON 预览（随入参即时生成，只读展示）。</summary>
    [ObservableProperty]
    private string _payloadPreview = "{}";

    partial void OnSelectedCommandChanged(AbbCommandOption value) => RefreshPayloadPreview();

    partial void OnTaskIdChanged(string value) => RefreshPayloadPreview();

    partial void OnSampleIdChanged(string value) => RefreshPayloadPreview();

    partial void OnCancelReasonChanged(string value) => RefreshPayloadPreview();

    /// <summary>按选中命令生成最小占位负载（协议 docs/ABB机器人通信协议.md 第四节；其余字段联调确认后再扩展）。</summary>
    private string BuildPayload()
    {
        return SelectedCommand?.Id switch
        {
            AbbCommandIds.TaskDispatch =>
                $$"""{"task_id":"{{TaskId}}","task_type":1,"sample_id":"{{SampleId}}","action":"PLACE","grip_height_mm":0,"source_slot":"","target_slot":""}""",
            AbbCommandIds.MeasureHeightDispatch =>
                $$"""{"task_id":"{{TaskId}}","sample_id":"{{SampleId}}"}""",
            AbbCommandIds.TaskCancelDispatch =>
                $$"""{"task_id":"{{TaskId}}","reason":"{{CancelReason}}"}""",
            _ => "{}",
        };
    }

    /// <summary>刷新负载预览（入参任一变化即调用）。</summary>
    private void RefreshPayloadPreview() => PayloadPreview = BuildPayload();

    /// <summary>发送手动命令（未接入时 SendAsync 抛 InvalidOperationException，错误码 4016，就地红字）。</summary>
    [RelayCommand]
    private async Task SendCommandAsync(CancellationToken ct)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        LastError = null;
        try
        {
            var message = new AbbMessage
            {
                IdCommand = SelectedCommand?.Id ?? 0,
                Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Data = BuildPayload(),
            };
            await _abbServer.SendAsync(message, ct);
            LastSentJson = message.ToLine();
            LastMessageTime = DateTime.Now.ToString("HH:mm:ss");
        }
        catch (Exception ex)
        {
            LastError = $"命令发送失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ===== 自定义 JSON 直发（联调排障：robot 侧按定序字段裁切解析时核对原始报文） =====

    /// <summary>自定义命令号。</summary>
    [ObservableProperty]
    private int _customCommandId;

    /// <summary>自定义负载 JSON 文本（单行，不得含换行——换行分帧）。</summary>
    [ObservableProperty]
    private string _customPayload = "{}";

    /// <summary>发送自定义 JSON 报文（信封照常填充命令号/时间戳；负载不合规范由接收方解析失败暴露）。</summary>
    [RelayCommand]
    private async Task SendCustomJsonAsync(CancellationToken ct)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        LastError = null;
        try
        {
            var payload = CustomPayload.ReplaceLineEndings("").Trim();
            var message = new AbbMessage
            {
                IdCommand = CustomCommandId,
                Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Data = payload,
            };
            await _abbServer.SendAsync(message, ct);
            LastSentJson = message.ToLine();
            LastMessageTime = DateTime.Now.ToString("HH:mm:ss");
        }
        catch (Exception ex)
        {
            LastError = $"自定义发送失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ===== 原文直发（联调排障：不加 JSON 信封，内容按 UTF-8 + 换行分帧原样下发） =====

    /// <summary>原文直发输入内容（发送时去除首尾换行，内部不得含换行——换行分帧）。</summary>
    [ObservableProperty]
    private string _rawInput = string.Empty;

    /// <summary>原文直发（内容不加信封原样发送；未接入时 SendRawAsync 抛 InvalidOperationException，错误码 4016，就地红字）。</summary>
    [RelayCommand]
    private async Task SendRawAsync(CancellationToken ct)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        LastError = null;
        try
        {
            var line = RawInput.ReplaceLineEndings("").Trim();
            if (line.Length == 0)
            {
                LastError = "原文发送失败：输入内容为空";
                return;
            }
            await _abbServer.SendRawAsync(line, ct);
            LastSentJson = line;
            LastMessageTime = DateTime.Now.ToString("HH:mm:ss");
        }
        catch (Exception ex)
        {
            LastError = $"原文发送失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ===== 报文监控 =====

    /// <summary>最近一次发送的报文 JSON 原文（含信封；与 logs/abb/ 通信日志一致）。</summary>
    [ObservableProperty]
    private string _lastSentJson = string.Empty;

    /// <summary>最近一次收到的报文 JSON 原文（100–103 上报经 MessageReceived 事件刷新）。</summary>
    [ObservableProperty]
    private string _lastReceivedJson = string.Empty;
}
