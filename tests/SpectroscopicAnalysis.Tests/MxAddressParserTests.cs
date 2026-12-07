using SpectroscopicAnalysis.Host.DeviceInterface.Plc;

namespace SpectroscopicAnalysis.Tests;

/// <summary>
/// 汇川 MX 位地址解析用例：MX 编号 → 线圈协议地址、位后缀校验、偏移叠加、非法格式拒绝。
/// </summary>
public class MxAddressParserTests
{
    [Theory]
    [InlineData("MX1000.0", 0, 16000)]  // 字编号×16 + 位号
    [InlineData("MX1000.1", 0, 16001)]
    [InlineData("MX1000", 0, 16000)]    // 位号缺省按 0
    [InlineData("MX0.15", 0, 15)]
    [InlineData("MX1000.0", 2, 16002)]  // 偏移叠加（探针实测后配置）
    [InlineData("MX1000.0", -2, 15998)]
    public void 合法地址_解析为线圈协议地址含偏移(string address, int offset, int expected)
    {
        Assert.Equal(expected, MxAddressParser.ParseCoil(address, offset));
    }

    [Theory]
    [InlineData("MX1000.16")]   // 位号越界
    [InlineData("MX1000.-1")]   // 位号负数
    [InlineData("MXabc")]       // 编号非数字
    [InlineData("MX-5")]        // 编号负数
    [InlineData("MW100")]       // 非 MX 前缀
    [InlineData("")]            // 空地址
    public void 非法地址_解析抛出(string address)
    {
        Assert.ThrowsAny<ArgumentException>(() => MxAddressParser.ParseCoil(address, 0));
    }
}
