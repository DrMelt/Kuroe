using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Composition.Tool;

/// <summary>按执行创建全部工具函数：合并节点的工具变量映射，按本轮工具面裁剪并给出可用定义，交给各工具源创建。</summary>
internal sealed class KuroeToolFactory(ToolRegistry tools, ToolFacePolicy face) : IToolFactory
{
    /// <inheritdoc/>
    public ToolProvision Create(
        IExecutionRequestEntry requests,
        LlmExecutionParameters parameters)
    {
        IReadOnlyList<ToolPath> paths = ExecutionToolPaths.For(
            parameters.Tools,
            requests.Request.OutputPorts,
            face.Paths);
        List<(ToolPath Prefix, IReadOnlyDictionary<string, string> Ports)> mappings =
        [
            .. parameters.ToolPorts
                .Select(pair => (Prefix: new ToolPath(pair.Key), Ports: pair.Value))
                .OrderByDescending(mapping => mapping.Prefix.Value.Length),
        ];

        Dictionary<string, IReadOnlyDictionary<string, ExecutionPortName>> portsByTool = tools.Definitions
            .Select(definition => (
                Definition: definition,
                Match: mappings.FirstOrDefault(mapping => mapping.Prefix.Allows(definition.Path.Value))))
            .Where(entry => entry.Match.Ports is not null)
            .ToDictionary(
                entry => entry.Definition.Path.Value,
                entry => (IReadOnlyDictionary<string, ExecutionPortName>)entry.Match.Ports.ToDictionary(
                    pair => pair.Key,
                    pair => new ExecutionPortName(pair.Value)));

        ToolContext context = new(
            new ExecutionPortAccess(requests.Request),
            portsByTool,
            requests,
            parameters.Attempt,
            parameters.MaxAttempts,
            paths)
        {
            AvailableDefinitions = tools.Within(paths),
        };

        return new ToolProvision(
            [.. tools.Sources.SelectMany(source => source.Create(context))],
            paths);
    }
}
