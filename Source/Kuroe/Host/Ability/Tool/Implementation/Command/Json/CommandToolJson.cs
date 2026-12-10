using System.Text.Json.Serialization;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Json;

/// <summary>命令工具配置的 JSON 绑定。读法由源生成固定。</summary>
[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(CommandToolConfigDto))]
[JsonSerializable(typeof(CommandToolDto))]
[JsonSerializable(typeof(CommandParameterDto))]
internal sealed partial class CommandToolJson : JsonSerializerContext;
