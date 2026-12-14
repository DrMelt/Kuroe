using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Results;

/// <summary>工具成功返回的数据部分：统一为 JSON 对象，由工具返回 schema 描述。</summary>
public readonly struct ToolPayload
{
    private readonly JsonElement _data;

    private ToolPayload(JsonElement data) => _data = data;

    /// <summary>工具业务数据，必须是 JSON 对象。</summary>
    public JsonElement Data => _data;

    /// <summary>空数据对象。</summary>
    public static ToolPayload Empty { get; } = FromObject([]);

    /// <summary>按 JSON 对象建立数据，元素被复制，调用方可以释放原文档。</summary>
    internal static ToolPayload FromObject(JsonObject data)
    {
        using JsonDocument document = JsonDocument.Parse(data.ToJsonString());

        return new ToolPayload(document.RootElement.Clone());
    }
}