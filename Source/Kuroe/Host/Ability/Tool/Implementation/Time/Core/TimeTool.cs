using System.ComponentModel;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;

namespace Kuroe.Host.Ability.Tool.Implementation.Time;

/// <summary>系统时间工具。</summary>
/// <param name="time">本地时间的来源。</param>
public sealed class TimeTool(TimeProvider time) : ITool
{
    /// <summary>获取当前系统时区与当地时间的函数定义。</summary>
    private static readonly ToolDefinition GetLocalTime =
        new(new ToolPath("GetLocalTime"), "获取当前系统时区与准确当地时间", [])
        {
            ReturnSchema = ToolReturnSchema.Of(ToolDataJson.Schema(TimeToolJson.Default.TimeToolData)),
        };

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; } =
    [
        GetLocalTime.BindData(_ =>
        {
            DateTimeOffset now = time.GetLocalNow();

            return ToolDataJson.Payload(
                new TimeToolData(
                    now.ToString("yyyy-MM-dd HH:mm:ss"),
                    now.ToString("zzz"),
                    (int)now.Offset.TotalMinutes),
                TimeToolJson.Default.TimeToolData);
        }),
    ];
}

/// <summary>本地时间结果。</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TimeToolData(
    [property: Description("当地时间，yyyy-MM-dd HH:mm:ss。")] string LocalTime,
    [property: Description("时区偏移，如 +08:00。")] string TimeZone,
    [property: Description("UTC 偏移分钟。")] int UtcOffsetMinutes) : IToolData;

/// <summary>时间工具 data 的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(TimeToolData))]
internal partial class TimeToolJson : JsonSerializerContext;
