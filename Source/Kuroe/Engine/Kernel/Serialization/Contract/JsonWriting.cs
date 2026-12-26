using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kuroe.Kernel.Serialization.Contract;

/// <summary>写入 JSON 文本的选项：非 ASCII 字符按原字符写出。</summary>
public static class JsonWriting
{
    /// <summary>新建写侧选项，缩进与空值省略取默认值。</summary>
    public static JsonSerializerOptions Create() =>
        new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

    /// <summary>按已有选项生成写侧选项，字段、命名、缩进与空值省略沿用来源。</summary>
    public static JsonSerializerOptions For(JsonSerializerOptions source) =>
        new(source)
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

    /// <summary>按源生成上下文生成写侧选项，字段、命名、缩进与空值省略沿用上下文声明。</summary>
    public static JsonSerializerOptions For(JsonSerializerContext? context) =>
        context is null
            ? throw new InvalidOperationException("JSON 源生成上下文未初始化。")
            : For(context.Options);
}