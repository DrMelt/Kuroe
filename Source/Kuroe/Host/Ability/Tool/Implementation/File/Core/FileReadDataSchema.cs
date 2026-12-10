using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>读取文件的 data schema：原文与按行两种 data 合成 anyOf，由文件实现自行维护。</summary>
static class FileReadDataSchema
{
    /// <summary>读取文件结果。</summary>
    public static ToolDataSchema Read { get; } = Create();

    /// <summary>把两个 data schema 写成 anyOf，再交给 data schema 角色校验。</summary>
    private static ToolDataSchema Create()
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("anyOf");
            ToolDataSchema.FromType(FileToolJson.Default.FileReadRawData).WriteTo(writer);
            ToolDataSchema.FromType(FileToolJson.Default.FileReadLinesData).WriteTo(writer);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        using JsonDocument document = JsonDocument.Parse(buffer.ToArray());

        return ToolDataSchema.FromJson(document.RootElement.Clone());
    }
}