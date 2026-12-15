using ApiHub.Contract.Models;
using ErrorOr;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using ExecutableNode = Kuroe.Flow.Graph.Contract.StaticGraph.ExecutableNode;
using Kuroe.Host.Ability.Runner.Contract;
using ModelErrors = Kuroe.Host.Ability.Node.Llm.ModelErrors;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;

/// <summary>执行节点到可用模型的解析：取节点模型输入端口的启动值，没有指定、没有声明或目录里没有时报错。</summary>
public sealed class NodeModelResolver(IModelAccess access) : IExecutionNodeDeclarationResolver
{
    /// <summary>解析执行节点使用的模型值。</summary>
    public ErrorOr<INodeDeclaration> Resolve(
        ExecutableNode executable,
        IPortTexts portTexts)
    {
        if (executable.Type.ModelPort is not { } modelPort)
        {
            return new UnmodeledDeclaration();
        }

        if (executable.FindInput(modelPort) is null)
        {
            return [ModelErrors.ModelPortMissing(executable.Label.Value, modelPort)];
        }

        if (portTexts.Text(modelPort) is not { Length: > 0 } value)
        {
            return [ModelErrors.ModelNotProvided(executable.Label.Value, modelPort)];
        }

        ErrorOr<ModelName> parsed = ModelName.Create(value);
        if (parsed.IsError)
        {
            return parsed.ErrorsOrEmptyList;
        }

        ErrorOr<Success> reachable = access.Check(parsed.Value);

        return reachable.IsError ? reachable.ErrorsOrEmptyList : new KuroeNodeDeclaration(parsed.Value);
    }

    /// <summary>没有模型端口的执行节点使用的空声明。</summary>
    private sealed record UnmodeledDeclaration : INodeDeclaration;
}
