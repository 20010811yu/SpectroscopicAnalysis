using SpectroscopicAnalysis.Host.DeviceInterface.Abb;
using SpectroscopicAnalysis.Host.ViewModels;

namespace SpectroscopicAnalysis.Tests;

/// <summary>机器人调试面板 ViewModel 测试（配置快照/保存/手动命令收发/报文监控）。</summary>
public class AbbRobotDebugViewModelTests
{
    private static AbbRobotDebugViewModel Create(FakeAbbRobotServer? server = null, FakeDeviceSettingsService? settings = null)
    {
        return new AbbRobotDebugViewModel(
            server ?? new FakeAbbRobotServer(),
            settings ?? new FakeDeviceSettingsService(),
            new AbbConnectionOptions(),
            new FakeUiDispatcher());
    }

    [Fact]
    public void 构造后_配置表单填充设置服务快照值()
    {
        var settings = new FakeDeviceSettingsService();
        var vm = Create(settings: settings);

        var abb = settings.GetAbbOptions();
        Assert.Equal(abb.Host, vm.AbbHost);
        Assert.Equal(abb.Port, vm.AbbPort);
        Assert.Equal(abb.ConnectTimeoutMs, vm.AbbConnectTimeoutMs);
        Assert.Equal(abb.ReadWriteTimeoutMs, vm.AbbReadWriteTimeoutMs);
        Assert.Equal(abb.RetryCount, vm.AbbRetryCount);
        Assert.Equal(abb.ReconnectIntervalMs, vm.AbbReconnectIntervalMs);
        Assert.Equal(abb.PollIntervalMs, vm.AbbPollIntervalMs);
        Assert.Equal($"{vm.AbbHost}:{vm.AbbPort}", vm.ListenAddressText);
        Assert.Equal("未接入", vm.ConnectionText);
    }

    [Fact]
    public async Task 测试连接_配置合法时显示校验通过与接入状态()
    {
        var server = new FakeAbbRobotServer { Connected = true };
        var vm = Create(server: server);

        await vm.TestAbbConnectionCommand.ExecuteAsync(null);

        Assert.Null(vm.LastError);
        Assert.Contains("配置校验通过", vm.AbbTestStatus);
        Assert.Contains("已接入", vm.AbbTestStatus);
        Assert.Empty(server.SentRawLines); // 未填测试发送内容时不下发
    }

    [Fact]
    public async Task 测试连接_已接入且填发送内容时原文下发()
    {
        var server = new FakeAbbRobotServer { Connected = true };
        var vm = Create(server: server);
        vm.TestSendText = "Server wrote-";

        await vm.TestAbbConnectionCommand.ExecuteAsync(null);

        Assert.Null(vm.LastError);
        Assert.Equal(["Server wrote-"], server.SentRawLines);
        Assert.Contains("发：Server wrote-", vm.ReceivedText);
    }

    [Fact]
    public async Task 测试连接_配置非法时红字提示且不落盘()
    {
        var settings = new FakeDeviceSettingsService();
        var vm = Create(settings: settings);
        vm.AbbPort = 0; // 越界

        await vm.TestAbbConnectionCommand.ExecuteAsync(null);

        Assert.NotNull(vm.LastError);
        Assert.Contains("ABB 连接配置非法", vm.LastError);
        Assert.Null(settings.LastSaved);
    }

    [Fact]
    public async Task 收到原文行_接收数据区追加时间戳与内容()
    {
        var server = new FakeAbbRobotServer();
        var vm = Create(server: server);

        server.TriggerRawLineReceived("hello");

        Assert.Contains("收：hello", vm.ReceivedText);
    }

    [Fact]
    public void 保存_调用设置服务且PLC节原样传回并刷新表单()
    {
        var settings = new FakeDeviceSettingsService();
        var vm = Create(settings: settings);
        vm.AbbPort = 9200;

        vm.SaveAbbCommand.Execute(null);

        Assert.Null(vm.LastError);
        Assert.NotNull(settings.LastSaved);
        Assert.Equal(settings.GetPlcOptions().Port, settings.LastSaved.Value.Plc.Port); // PLC 节原样
        Assert.Equal(9200, settings.LastSaved.Value.Abb.Port);
        Assert.Equal(9200, vm.AbbPort); // ReloadFromOptions 后表单与快照一致
        Assert.Contains("已保存", vm.AbbSaveStatus);
    }

    [Fact]
    public void 保存_校验失败红字提示不落盘()
    {
        var settings = new FakeDeviceSettingsService
        {
            SaveError = () => new InvalidOperationException("[4015] ABB 连接配置非法：Port 越界（0，须 1–65535）"),
        };
        var vm = Create(settings: settings);
        vm.AbbPort = 0;

        vm.SaveAbbCommand.Execute(null);

        Assert.NotNull(vm.LastError);
        Assert.Contains("保存失败", vm.LastError);
        Assert.Null(settings.LastSaved);
        Assert.Null(vm.AbbSaveStatus);
    }

    [Fact]
    public void 未接入时发送命令_写红字且不发出报文()
    {
        var server = new FakeAbbRobotServer { Connected = false };
        var vm = Create(server: server);

        vm.SendCommandCommand.Execute(null);

        Assert.NotNull(vm.LastError);
        Assert.Contains("命令发送失败", vm.LastError);
        Assert.Empty(server.SentMessages);
    }

    [Fact]
    public async Task 接入后发送200任务下发_报文命令号与负载字段正确()
    {
        var server = new FakeAbbRobotServer { Connected = true };
        var vm = Create(server: server);
        vm.TaskId = "T001";
        vm.SampleId = "S001";

        await vm.SendCommandCommand.ExecuteAsync(null);

        Assert.Null(vm.LastError);
        var message = Assert.Single(server.SentMessages);
        Assert.Equal(AbbCommandIds.TaskDispatch, message.IdCommand);
        Assert.Contains("\"task_id\":\"T001\"", message.Data);
        Assert.Contains("\"sample_id\":\"S001\"", message.Data);
        Assert.Equal(message.ToLine(), vm.LastSentJson);
        Assert.NotNull(vm.LastMessageTime);
    }

    [Fact]
    public async Task 切换命令后发送_负载随命令变化()
    {
        var server = new FakeAbbRobotServer { Connected = true };
        var vm = Create(server: server);
        vm.TaskId = "T002";

        vm.SelectedCommand = vm.CommandOptions.Single(o => o.Id == AbbCommandIds.TaskCancelDispatch);
        Assert.Contains("\"reason\":\"MANUAL\"", vm.PayloadPreview);
        await vm.SendCommandCommand.ExecuteAsync(null);

        Assert.Equal(AbbCommandIds.TaskCancelDispatch, server.SentMessages.Single().IdCommand);
    }

    [Fact]
    public async Task 自定义JSON直发_负载换行被剔除且命令号随输入()
    {
        var server = new FakeAbbRobotServer { Connected = true };
        var vm = Create(server: server);
        vm.CustomCommandId = 200;
        vm.CustomPayload = "{\"task_id\":\"T003\",\n\"sample_id\":\"S003\"}";

        await vm.SendCustomJsonCommand.ExecuteAsync(null);

        var message = Assert.Single(server.SentMessages);
        Assert.Equal(200, message.IdCommand);
        Assert.DoesNotContain("\n", message.Data);
        Assert.Contains("\"sample_id\":\"S003\"", message.Data);
    }

    [Fact]
    public async Task 原文直发_内容去换行原样下发()
    {
        var server = new FakeAbbRobotServer { Connected = true };
        var vm = Create(server: server);
        vm.RawInput = "hello\r\n";

        await vm.SendRawCommand.ExecuteAsync(null);

        Assert.Null(vm.LastError);
        Assert.Single(server.SentRawLines);
        Assert.Equal("hello", server.SentRawLines[0]);
        Assert.Equal("hello", vm.LastSentJson);
        Assert.NotNull(vm.LastMessageTime);
    }

    [Fact]
    public async Task 原文直发_未接入时红字提示且不发送()
    {
        var server = new FakeAbbRobotServer { Connected = false };
        var vm = Create(server: server);
        vm.RawInput = "hello";

        await vm.SendRawCommand.ExecuteAsync(null);

        Assert.NotNull(vm.LastError);
        Assert.Contains("原文发送失败", vm.LastError);
        Assert.Empty(server.SentRawLines);
    }

    [Fact]
    public async Task 原文直发_空输入红字提示且不发送()
    {
        var server = new FakeAbbRobotServer { Connected = true };
        var vm = Create(server: server);
        vm.RawInput = "   ";

        await vm.SendRawCommand.ExecuteAsync(null);

        Assert.NotNull(vm.LastError);
        Assert.Contains("输入内容为空", vm.LastError);
        Assert.Empty(server.SentRawLines);
    }

    [Fact]
    public void 收到机器人上报_报文监控区更新JSON与时间()
    {
        var server = new FakeAbbRobotServer();
        var vm = Create(server: server);
        var report = new AbbMessage
        {
            IdCommand = AbbCommandIds.StatusReport,
            Timestamp = "2026-12-09 10:15:30",
            Data = "{\"mode\":\"AUTO\"}",
        };

        server.TriggerMessageReceived(report);

        Assert.Equal(report.ToLine(), vm.LastReceivedJson);
        Assert.NotNull(vm.LastMessageTime);
    }

    [Fact]
    public void 机器人接入断开事件_接入状态文本联动()
    {
        var server = new FakeAbbRobotServer();
        var vm = Create(server: server);

        server.TriggerConnectionChanged(true);
        Assert.True(vm.IsRobotConnected);
        Assert.Equal("已接入", vm.ConnectionText);

        server.TriggerConnectionChanged(false);
        Assert.False(vm.IsRobotConnected);
        Assert.Equal("未接入", vm.ConnectionText);
    }
}
