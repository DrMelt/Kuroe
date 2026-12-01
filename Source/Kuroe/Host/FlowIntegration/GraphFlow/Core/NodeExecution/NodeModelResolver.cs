using ApiHub.Shared.Models;
using ErrorOr;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using ExecutableNode = Kuroe.Flow.Graph.Shared.StaticGraph.ExecutableNode;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Host.Ability.Runner.Shared;
using ModelErrors = Kuroe.Host.Ability.Node.Llm.ModelErrors;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;

/// <summary>执行节点到可用模型的解析：取静态端口 MODEL_NAME 的值，没有声明或目录里没有时报错。</summary>
public sealed class NodeModelResolver(IModelAccess access) : IExecutionNodeDeclarationResolver
{
    /// <summary>解析执行节点使用的模型值。</summary>
    public ErrorOr<INodeDeclaration> For(
        ExecutableNode executable,
        IPortTexts portTexts)
    {
        if (executable.FindInput(LlmNodeTypes.ModelPort) is not { Role: InputRole.Configuration })
        {
            return [ModelErrors.ModelMissing(executable.Label.Value)];
        }

        if (portTexts.Text(LlmNodeTypes.ModelPort) is not { Length: > 0 } value)
        {
            return [ModelErrors.ModelNotProvided(executable.Label.Value)];
        }

        ErrorOr<ModelName> parsed = ModelName.Create(value);
        if (parsed.IsError)
        {
            return parsed.ErrorsOrEmptyList;
        }

        ErrorOr<Success> reachable = access.Check(parsed.Value);

        return reachable.IsError ? reachable.ErrorsOrEmptyList : new KuroeNodeDeclaration(parsed.Value);
    }
}
