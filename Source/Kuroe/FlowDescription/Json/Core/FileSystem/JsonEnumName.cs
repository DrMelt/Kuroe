using System.Text.Json;

namespace Kuroe.FlowDescription.Json.FileSystem;

/// <summary>文件里的名字取值：枚举按名称读取，只接受已定义的名称，数字与未定义名称都不接受。</summary>
static class JsonEnumName
{
    /// <summary>按名称解析枚举取值：值必须是文本，且是已定义的名称。</summary>
    public static bool TryParseName<TEnum>(JsonElement element, out TEnum value) where TEnum : struct, Enum
    {
        value = default;

        return element.ValueKind == JsonValueKind.String && TryParseName(element.GetString(), out value);
    }

    /// <summary>按名称解析枚举取值：只接受已定义的名称，数字与未定义名称都不接受。</summary>
    public static bool TryParseName<TEnum>(string? text, out TEnum value) where TEnum : struct, Enum =>
        Enum.TryParse(text, ignoreCase: true, out value)
        && Enum.IsDefined(value)
        && text is not null
        && text.Equals(value.ToString(), StringComparison.OrdinalIgnoreCase);
}