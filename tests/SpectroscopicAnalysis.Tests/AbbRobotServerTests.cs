using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SpectroscopicAnalysis.Host.DeviceInterface.Abb;
using SpectroscopicAnalysis.Host.LoggingAlarm;

namespace SpectroscopicAnalysis.Tests;

/// <summary>
/// ABB 机器人 TCP 服务端用例（内存 TcpClient 模拟机器人接入）：
/// 收到上报事件、下发下发帧（换行分帧 JSON 逐字段断言）、非法 JSON 进错误链 4016 不崩溃、断线后可重接、未接入下发抛 4016。
/// </summary>
public class AbbRobotServerTests
{
    private static AbbConnectionOptions CreateOptions(int port) => new()
    {
        Host = "127.0.0.1",
        Port = port,
        ReadWriteTimeoutMs = 2000,
        ReconnectIntervalMs = 200,
    };

    private static AbbRobotServer CreateServer(AbbConnectionOptions options, FakeErrorCollector errors) =>
        new(options, errors, new SystemLogCollector(), NullLogger<AbbRobotServer>.Instance);

    /// <summary>等待端口就绪（探测本地端口可建连即认为监听中）。</summary>
    private static async Task WaitForListeningAsync(int port, int timeoutMs = 5000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            try
            {
                using var probe = new TcpClient();
                await probe.ConnectAsync(IPAddress.Loopback, port);
                return; // 能连上说明监听就绪（探测连接由服务端按"新接入替换旧连接"处理）
            }
            catch (SocketException)
            {
                await Task.Delay(20);
            }
        }
        Assert.Fail("服务端监听未就绪");
    }

    [Fact]
    public async Task 机器人接入_收到上报触发事件_下发帧逐字段断言()
    {
        var port = GetFreePort();
        var errors = new FakeErrorCollector();
        var server = CreateServer(CreateOptions(port), errors);
        using var cts = new CancellationTokenSource();
        var runTask = server.StartAsync(cts.Token);

        AbbMessage? received = null;
        var receivedSignal = new TaskCompletionSource();
        server.MessageReceived += (_, e) =>
        {
            received = e.Message;
            receivedSignal.TrySetResult();
        };

        await WaitForListeningAsync(port);
        // 模拟机器人：建连 → 上报一行 JSON
        using var robot = new TcpClient();
        await robot.ConnectAsync(IPAddress.Loopback, port);
        var stream = robot.GetStream();
        var report = """{"id_command":100,"timestamp":"2026-12-07 10:00:00","data":"{\"task\":1}"}""";
        var bytes = Encoding.UTF8.GetBytes(report + "\n");
        await stream.WriteAsync(bytes);
        await stream.FlushAsync();

        await receivedSignal.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(AbbCommandIds.StatusReport, received!.IdCommand);
        Assert.Contains("task", received.Data);

        // 下发：机器人侧应收到单行 JSON（换行结尾，字段齐全）
        var recvSignal = new TaskCompletionSource<string>();
        _ = Task.Run(async () =>
        {
            var buffer = new byte[1024];
            var n = await stream.ReadAsync(buffer);
            recvSignal.TrySetResult(Encoding.UTF8.GetString(buffer, 0, n));
        });
        await server.SendAsync(new AbbMessage { IdCommand = AbbCommandIds.TaskDispatch, Timestamp = "2026-12-07 10:00:01", Data = "{\"sample\":\"S001\"}" }, CancellationToken.None);
        var sent = await recvSignal.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.EndsWith("\n", sent, StringComparison.Ordinal);
        Assert.Contains("\"id_command\":200", sent);
        Assert.Contains("S001", sent);

        cts.Cancel();
        await Task.WhenAny(runTask, Task.Delay(2000));
    }

    [Fact]
    public async Task 非法JSON_进错误链4016_连接保持可继续收发()
    {
        var port = GetFreePort();
        var errors = new FakeErrorCollector();
        var server = CreateServer(CreateOptions(port), errors);
        using var cts = new CancellationTokenSource();
        var runTask = server.StartAsync(cts.Token);

        await WaitForListeningAsync(port);
        using var robot = new TcpClient();
        await robot.ConnectAsync(IPAddress.Loopback, port);
        var stream = robot.GetStream();

        // 发一行非法 JSON：应记 4016 且连接不断
        await stream.WriteAsync(Encoding.UTF8.GetBytes("not-json\n"));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!errors.Collected.Any(c => c.Code == ErrorCodes.AbbRobotCommFailed) && sw.ElapsedMilliseconds < 5000)
        {
            await Task.Delay(20);
        }
        Assert.Contains(errors.Collected, c => c.Code == ErrorCodes.AbbRobotCommFailed);

        // 连接仍在：随后合法报文可正常送达
        var receivedSignal = new TaskCompletionSource();
        server.MessageReceived += (_, _) => receivedSignal.TrySetResult();
        await stream.WriteAsync(Encoding.UTF8.GetBytes("{\"id_command\":100,\"timestamp\":\"t\",\"data\":\"{}\"}\n"));
        await receivedSignal.Task.WaitAsync(TimeSpan.FromSeconds(5));

        cts.Cancel();
        await Task.WhenAny(runTask, Task.Delay(2000));
    }

    [Fact]
    public async Task 机器人断开_服务端继续监听_可重接()
    {
        var port = GetFreePort();
        var errors = new FakeErrorCollector();
        var server = CreateServer(CreateOptions(port), errors);
        using var cts = new CancellationTokenSource();
        var runTask = server.StartAsync(cts.Token);

        var connected = 0;
        var twoConnections = new TaskCompletionSource();
        server.ConnectionChanged += (_, e) =>
        {
            if (e.Connected)
            {
                connected++;
                if (connected == 2)
                {
                    twoConnections.TrySetResult();
                }
            }
        };

        await WaitForListeningAsync(port);
        // 第一次接入后断开
        var robot1 = new TcpClient();
        await robot1.ConnectAsync(IPAddress.Loopback, port);
        robot1.Dispose();
        // 第二次接入
        await WaitForListeningAsync(port);
        using var robot2 = new TcpClient();
        await robot2.ConnectAsync(IPAddress.Loopback, port);

        await twoConnections.Task.WaitAsync(TimeSpan.FromSeconds(5));

        cts.Cancel();
        await Task.WhenAny(runTask, Task.Delay(2000));
    }

    [Fact]
    public async Task 未接入下发_抛4016异常()
    {
        var port = GetFreePort();
        var server = CreateServer(CreateOptions(port), new FakeErrorCollector());
        using var cts = new CancellationTokenSource();
        var runTask = server.StartAsync(cts.Token);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => server.SendAsync(new AbbMessage { IdCommand = AbbCommandIds.TaskDispatch }, CancellationToken.None));
        Assert.Contains(((int)ErrorCodes.AbbRobotCommFailed).ToString(), ex.Message);

        cts.Cancel();
        await Task.WhenAny(runTask, Task.Delay(2000));
    }

    /// <summary>取一个空闲端口（绑定 0 由系统分配后读取）。</summary>
    private static int GetFreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }
}
