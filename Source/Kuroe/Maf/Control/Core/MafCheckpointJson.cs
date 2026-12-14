using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Kernel.Serialization.Contract;
using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Control;

/// <summary>MAF 检查点负载的 JSON 绑定：消息与工作流状态值使用源生成类型信息。</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(MafStartMessage))]
[JsonSerializable(typeof(MafStepMessage))]
[JsonSerializable(typeof(MafInstanceId))]
[JsonSerializable(typeof(MafInstanceId[]))]
[JsonSerializable(typeof(MafNodeId))]
[JsonSerializable(typeof(PublicationRevision))]
[JsonSerializable(typeof(MafContextValue[]))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(JsonElement))]
internal sealed partial class MafCheckpointJson : JsonSerializerContext
{
    private static readonly Lazy<JsonSerializerOptions> LazyWrite = new(static () => JsonWriting.For(Default!.Options));

    /// <summary>写侧选项。</summary>
    internal static JsonSerializerOptions WriteOptions => LazyWrite.Value;
}