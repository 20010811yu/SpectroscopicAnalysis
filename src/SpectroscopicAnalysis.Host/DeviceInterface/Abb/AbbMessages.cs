using System.Text.Json.Serialization;

namespace SpectroscopicAnalysis.Host.DeviceInterface.Abb;

/// <summary>
/// ABB 机器人通信报文封装（换行分帧 JSON：单行 UTF-8 JSON + '\n'）。
/// 结构刻意扁平：命令号 + 文本负载，负载具体字段由各命令的 DTO 在联调确认指令集后再强类型化。
/// </summary>
public sealed record AbbMessage
{
    /// <summary>命令号（见 <see cref="AbbCommandIds"/>）。</summary>
    [JsonPropertyName("id_command")]
    public int IdCommand { get; init; }

    /// <summary>报文发送时间戳（yyyy-MM-dd HH:mm:ss，本地时间）。</summary>
    [JsonPropertyName("timestamp")]
    public string Timestamp { get; init; } = string.Empty;

    /// <summary>负载 JSON 文本（各命令的具体数据；空负载传 "{}"）。</summary>
    [JsonPropertyName("data")]
    public string Data { get; init; } = "{}";

    /// <summary>序列化为单行 JSON（属性名走 JsonPropertyName；负载内不含换行，保证换行分帧不被破坏）。</summary>
    public string ToLine() => System.Text.Json.JsonSerializer.Serialize(this,
        new System.Text.Json.JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.Never });
}
