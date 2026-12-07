using Microsoft.Extensions.Configuration;
using SpectroscopicAnalysis.Host.DeviceInterface.Abb;
using SpectroscopicAnalysis.Host.LoggingAlarm;
using System.Collections.Generic;

namespace SpectroscopicAnalysis.Tests;

/// <summary>
/// ABB 机器人连接配置用例：默认值合法、越界快速失败（错误码 4015）、appsettings "Abb" 节 Bind 映射正确。
/// </summary>
public class AbbConnectionOptionsTests
{
    [Fact]
    public void 默认值_校验通过()
    {
        var options = new AbbConnectionOptions();
        options.Validate();
    }

    [Fact]
    public void 默认值_为ABB服务端常规取值()
    {
        var options = new AbbConnectionOptions();
        Assert.Equal("0.0.0.0", options.Host); // 服务端模式：监听所有网卡
        Assert.Equal(9100, options.Port);
        Assert.Equal(1000, options.PollIntervalMs);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65536)]
    [InlineData(-1)]
    public void 端口越界_校验抛出(int port)
    {
        var options = new AbbConnectionOptions { Port = port };
        var ex = Assert.Throws<InvalidOperationException>(options.Validate);
        Assert.Contains(((int)ErrorCodes.AbbConnectionConfigInvalid).ToString(), ex.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void 超时非正数_校验抛出(int timeoutMs)
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            new AbbConnectionOptions { ConnectTimeoutMs = timeoutMs }.Validate());
        Assert.Contains("ConnectTimeoutMs", ex.Message);
    }

    [Fact]
    public void Host为空_校验抛出()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            new AbbConnectionOptions { Host = " " }.Validate());
        Assert.Contains("Host", ex.Message);
    }

    [Fact]
    public void RetryCount小于1_校验抛出()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            new AbbConnectionOptions { RetryCount = 0 }.Validate());
        Assert.Contains("RetryCount", ex.Message);
    }

    [Fact]
    public void Bind映射_Abb节_字段逐项正确()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Abb:Host"] = "192.168.1.50",
            ["Abb:Port"] = "9100",
            ["Abb:ConnectTimeoutMs"] = "3000",
            ["Abb:ReadWriteTimeoutMs"] = "5000",
            ["Abb:RetryCount"] = "3",
            ["Abb:ReconnectIntervalMs"] = "5000",
            ["Abb:PollIntervalMs"] = "1000",
        }).Build();
        var options = new AbbConnectionOptions();
        config.GetSection("Abb").Bind(options);
        options.Validate();

        Assert.Equal("192.168.1.50", options.Host);
        Assert.Equal(9100, options.Port);
        Assert.Equal(3000, options.ConnectTimeoutMs);
        Assert.Equal(5000, options.ReadWriteTimeoutMs);
        Assert.Equal(3, options.RetryCount);
        Assert.Equal(5000, options.ReconnectIntervalMs);
        Assert.Equal(1000, options.PollIntervalMs);
    }
}
