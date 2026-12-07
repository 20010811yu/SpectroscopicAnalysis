namespace SpectroscopicAnalysis.Host.DeviceInterface.Plc;

/// <summary>
/// 汇川 MX 位地址解析器："MX&lt;字编号&gt;[.&lt;位号&gt;]" → Modbus 线圈协议地址。
/// MX 为字.位语义：线圈协议地址 = 字编号 × 16 + 位号（MX1000.0→16000、MX1000.1→16001，位号缺省按 0）；
/// <see cref="PlcConnectionOptions.AddressOffset"/> 由通信层统一叠加（plc-address-offset 技能：
/// 偏移禁止在调用点手工加减；真实映射联调探针实测后回填配置）。
/// </summary>
public static class MxAddressParser
{
    /// <summary>每字位数（字.位寻址折算线圈的固定基数）。</summary>
    private const int BitsPerWord = 16;

    /// <summary>
    /// 解析 MX 地址为 Modbus 线圈协议地址（含偏移）。
    /// 非法格式抛 <see cref="ArgumentException"/>（调用方包装错误码 4005/4006 上下文）。
    /// </summary>
    /// <param name="address">MX 地址字符串，如 "MX1000.0" / "MX1000.1" / "MX1000"。</param>
    /// <param name="addressOffset">统一地址偏移量（协议地址 = 折算地址 + 偏移）。</param>
    /// <returns>Modbus 线圈协议地址（0 基）。</returns>
    public static int ParseCoil(string address, int addressOffset)
    {
        if (string.IsNullOrWhiteSpace(address))
            Throw(address, "地址为空");

        var body = address.Trim();
        if (!body.StartsWith("MX", StringComparison.OrdinalIgnoreCase))
            Throw(address, $"非 MX 位地址前缀（{body}）");

        var indexPart = body[2..];
        var bit = 0;
        var dotIndex = indexPart.IndexOf('.');
        if (dotIndex >= 0)
        {
            var bitPart = indexPart[(dotIndex + 1)..];
            if (!int.TryParse(bitPart, out bit) || bit is < 0 or >= BitsPerWord)
                Throw(address, $"位号非法（.{bitPart}，须 0–{BitsPerWord - 1}）");
            indexPart = indexPart[..dotIndex];
        }

        if (!int.TryParse(indexPart, out var index) || index < 0)
            Throw(address, $"MX 编号非法（{indexPart}）");

        return index * BitsPerWord + bit + addressOffset;

        static void Throw(string address, string detail) =>
            throw new ArgumentException($"MX 地址解析失败：{detail}（地址：{address}）");
    }
}
