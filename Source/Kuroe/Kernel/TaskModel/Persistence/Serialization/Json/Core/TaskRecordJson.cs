using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Serialization.Contract;
using Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract;

namespace Kuroe.Kernel.TaskModel.Persistence.Serialization.Json;

/// <summary>存档文件的 JSON 绑定。读取拒绝未定义字段，写出省略 null 字段并保留非 ASCII 字符。</summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(TaskRecordDocument))]
internal sealed partial class TaskRecordJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default!.Options));

    /// <summary>写侧选项：沿用源生成声明，输出缩进与不转义非 ASCII 字符。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}
