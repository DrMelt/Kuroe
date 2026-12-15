using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>内置对话的一个模式及其放行的工具路径前缀。</summary>
public sealed record DialogueToolGroup(string Name, IReadOnlyList<ToolPath> Tools);

/// <summary>工具面的状态查询工具。列出内置对话各模式放行的路径前缀与配置的命令工具及其调用名与路径。</summary>
public sealed class ToolboxKuroeInfoTool
{
    private readonly IReadOnlyList<DialogueToolGroup> _dialogueGroups;
    private readonly IReadOnlyList<ConfiguredTool> _configuredTools;

    /// <summary>列出工具面的函数定义。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("KuroeInfo/ListTools"),
        "列出内置对话各模式放行的路径前缀与配置的命令工具及其调用名与路径。",
        ToolInputSchema.Empty,
        KuroeInfoToolJson.Default.ToolboxData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用内置对话各模式的工具白名单与配置的工具建立工具。</summary>
    public ToolboxKuroeInfoTool(
        IReadOnlyList<DialogueToolGroup> dialogueGroups,
        IReadOnlyList<ConfiguredTool> configuredTools)
    {
        _dialogueGroups = dialogueGroups;
        _configuredTools = configuredTools;
        Function = ToolFunction.Bind(Definition, Describe);
    }

    /// <summary>工具面的结构化概况。</summary>
    private ErrorOr<ToolPayload> Describe()
    {
        ToolboxData data = new(
            [
                .. _dialogueGroups.Select(group => new DialogueGroupData(
                    group.Name,
                    [.. group.Tools.OrderBy(path => path.Value).Select(path => path.Value)])),
            ],
            [
                .. _configuredTools.Select(tool => new ConfiguredToolData(
                    tool.Definition.Path.CallName.Value,
                    tool.Definition.Path.Value,
                    tool.Definition.Description,
                    tool.Configuration,
                    [.. ParameterNames(tool.Definition.InputSchema.Json)])),
            ]);

        return ToolDataJson.Payload(data, KuroeInfoToolJson.Default.ToolboxData);
    }

    /// <summary>输入 schema 的属性名。</summary>
    private static IReadOnlyList<string> ParameterNames(JsonElement schema) =>
        schema.TryGetProperty("properties", out JsonElement properties)
            ? [.. properties.EnumerateObject().Select(property => property.Name)]
            : [];
}
