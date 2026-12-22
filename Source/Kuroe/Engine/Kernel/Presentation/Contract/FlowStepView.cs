using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>流程步骤事实：路径、标签、种类、状态、输入、输出与执行列表。
/// 执行器身份取自节点类型绑定或步骤的执行装配，用于定位该步骤的执行报告解码器。</summary>
public sealed record FlowStepView(
    string Path,
    string Label,
    string Kind,
    FlowItemState State,
    IReadOnlyList<FlowPortView> Inputs,
    IReadOnlyList<FlowPortView> Outputs,
    IReadOnlyList<FlowExecutionView> Executions,
    int MaxExecutions,
    ExecutorIdentity Executor)
{
    /// <summary>未配置上限时的默认执行上限。</summary>
    public const int DefaultMaxExecutions = 100;
    /// <summary>所属分组的路径，根级步骤为空。</summary>
    public string? GroupPath { get; init; }

    /// <summary>该步骤当前进展所属的实例标识。</summary>
    public string Instance { get; init; } = "root";

    /// <summary>该步骤已启动的执行数。</summary>
    public int ExecutionCount { get; init; }

    /// <summary>当前阻塞是否可恢复。</summary>
    public bool CanRestore { get; init; }

    /// <summary>当前阻塞的原因，未阻塞时为空。</summary>
    public string? Block { get; init; }

    /// <summary>模板中的模型名，未绑定时为空。</summary>
    public string? Model { get; init; }

    /// <summary>模板中的类型属性。</summary>
    public IReadOnlyList<FlowAttributeView> Attributes { get; init; } = [];

    /// <summary>模板中的来源绑定，按启动组给出。</summary>
    public IReadOnlyList<FlowSourceBinding> SourceBindings { get; init; } = [];
}