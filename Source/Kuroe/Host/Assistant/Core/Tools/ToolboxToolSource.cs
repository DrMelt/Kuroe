using Kuroe.Host.Assistant.Dialogue;
using Kuroe.Host.Ability.Tool.Contract;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

namespace Kuroe.Host.Assistant.Tools;

/// <summary>工具面状态查询源：内置对话各模式白名单与配置工具的只读呈现。函数只在本轮放行时创建。</summary>
internal sealed class ToolboxToolSource(
    IReadOnlyList<DialogueMode> modes,
    IReadOnlyList<ConfiguredTool> configuredTools) : ToolSource(EntriesOf(modes, configuredTools))
{
    private static IReadOnlyList<ToolEntry> EntriesOf(
        IReadOnlyList<DialogueMode> modes,
        IReadOnlyList<ConfiguredTool> configuredTools)
    {
        IReadOnlyList<DialogueToolGroup> groups =
        [
            .. modes.Select(mode => new DialogueToolGroup(mode.DisplayName, mode.Tools)),
        ];

        return
        [
            ToolEntry.Of(
                ToolboxKuroeInfoTool.Definition,
                () => new ToolboxKuroeInfoTool(groups, configuredTools).Function),
        ];
    }
}