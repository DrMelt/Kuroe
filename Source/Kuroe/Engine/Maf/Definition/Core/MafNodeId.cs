using ErrorOr;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Maf.Definition;

/// <summary>MAF 目标图节点标识。步骤与容器发布节点共用，执行步骤标识由它给出。</summary>
public readonly record struct MafNodeId(string Value)
{
    /// <summary>解析节点标识，拒绝空、全空白或含 / 的文本。</summary>
    public static ErrorOr<MafNodeId> Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Contains('/'))
        {
            return [Error.Validation(FlowErrorCodes.FlowComposition, "节点标识不能为空或含 /。")];
        }

        string trimmed = value.Trim();

        return trimmed == MafFlowDefinition.StartExecutorId
            ? [Error.Validation(FlowErrorCodes.FlowComposition, "节点标识不能使用开始执行器的保留标识。")]
            : new MafNodeId(trimmed);
    }

    /// <summary>按路径构造节点标识：各段先转义再以 · 连接，不同路径不会拼出同一标识。</summary>
    public static MafNodeId FromPath(MafPath path) => new(path.Encode());

    /// <summary>对应的执行步骤标识。</summary>
    public ExecutionStepId ToExecutionStepId() => new(Value);

    /// <summary>对应的流程步骤路径。</summary>
    public FlowStepPath ToPath() => FlowStepPath.Of(Value);

    /// <inheritdoc/>
    public override string ToString() => Value;
}