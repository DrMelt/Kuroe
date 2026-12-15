using Kuroe.Host.Ability.Tool.Surface;

namespace Kuroe.Host.Ability.Tool.Implementation.ToolSchema;

/// <summary>工具返回 schema 查询工具源，按本轮工具面的可用定义创建函数。</summary>
public sealed class SchemaToolSource() : ToolSource(
[
    new(SchemaTool.Definition, (_, context) => new SchemaTool(context.AvailableDefinitions).Function),
])
{
}
