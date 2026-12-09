using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Implementation.Source;

/// <summary>导出资料工具的返回 schema，由 data 类型生成。</summary>
static class SourceToolSchemas
{
    /// <summary>目录列表结果。</summary>
    public static JsonElement List { get; } =
        Result(ToolDataJson.Schema(SourceToolJson.Default.SourceListData));

    /// <summary>按行读取结果。</summary>
    public static JsonElement Read { get; } =
        Result(ToolDataJson.Schema(SourceToolJson.Default.SourceReadData));

    /// <summary>把 data schema 包成完整返回 schema。</summary>
    private static JsonElement Result(JsonElement data) => ToolReturnSchema.Of(data);
}
