using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>内置对话的一个模式及其放行的工具路径前缀。</summary>
public sealed record DialogueToolGroup(string Name, IReadOnlyList<ToolPath> Tools);

/// <summary>工具面的状态查询工具。列出内置对话各模式放行的路径前缀与配置的命令工具及其调用名与路径。</summary>
public sealed class ToolboxKuroeInfoTool : ITool
{
    private readonly IReadOnlyList<DialogueToolGroup> _dialogueGroups;
    private readonly IReadOnlyList<ConfiguredTool> _configuredTools;

    /// <summary>列出工具面的函数定义。</summary>
    private static readonly ToolDefinition ListTools = ToolDefinition.WithData(
        new ToolPath("KuroeInfo/ListTools"),
        "列出内置对话各模式放行的路径前缀与配置的命令工具及其调用名与路径。",
        ToolInputSchema.Empty,
        KuroeInfoToolJson.Default.ToolboxData);

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>用内置对话各模式的工具白名单与配置的工具建立载体。</summary>
    public ToolboxKuroeInfoTool(
        IReadOnlyList<DialogueToolGroup> dialogueGroups,
        IReadOnlyList<ConfiguredTool> configuredTools)
    {
        _dialogueGroups = dialogueGroups;
        _configuredTools = configuredTools;
        Functions = [ListTools.BindData(Describe)];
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
