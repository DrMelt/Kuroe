using Kuroe.Host.Ability.Tool.Surface;

namespace Kuroe.Host.Ability.Tool.Implementation.ToolSchema;

/// <summary>工具清单查询工具源，按本轮工具面的可用定义创建函数。</summary>
public sealed class AvailableToolsToolSource() : ToolSource(
[
    new(AvailableToolsTool.Definition, (_, context) => new AvailableToolsTool(context.AvailableDefinitions).Function),
])
{
}
