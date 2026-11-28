using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Compilation.Shared;

/// <summary>MAF 步骤的执行能力映射：按节点类型给出执行器绑定与可选输出投影。</summary>
public interface IMafNodeExecutions
{
    /// <summary>取执行器绑定，未注册时为空。</summary>
    IExecutionBinder? Execution(INodeType type);

    /// <summary>取步骤输出投影，未注册时为空。</summary>
    IMafStepOutputProjection? Projection(INodeType type);
}
