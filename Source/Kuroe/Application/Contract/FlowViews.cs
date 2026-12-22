namespace Kuroe.Application.Contract;

/// <summary>流程的只读事实视图。</summary>
public interface IFlowView
{
    /// <summary>流程名。</summary>
    string Name { get; }

    /// <summary>流程种类。</summary>
    string Kind { get; }

    /// <summary>流程说明，未写时为空。</summary>
    string? Description { get; }

    /// <summary>开始端口。</summary>
    IReadOnlyList<FlowPortView> StartPorts { get; }

    /// <summary>步骤列表，按流程顺位排列。</summary>
    IReadOnlyList<FlowStepView> Steps { get; }

    /// <summary>分组或容器列表。</summary>
    IReadOnlyList<FlowGroupView> Groups { get; }

    /// <summary>给出该视图的流程实现标识。</summary>
    FlowImplementation Implementation { get; }

    /// <summary>流程级的领域属性。</summary>
    IReadOnlyList<FlowAttributeView> Attributes => [];

    /// <summary>按步骤路径取顺位，不存在时为空。</summary>
    int? IndexOf(string path);
}

/// <summary>可构造的流程事实视图。</summary>
public sealed record FlowView(
    string Name,
    string Kind,
    string? Description,
    IReadOnlyList<FlowPortView> StartPorts,
    IReadOnlyList<FlowStepView> Steps,
    IReadOnlyList<FlowGroupView> Groups,
    FlowImplementation Implementation) : IFlowView
{
    /// <inheritdoc/>
    public IReadOnlyList<FlowAttributeView> Attributes { get; init; } = [];

    /// <inheritdoc/>
    public int? IndexOf(string path)
    {
        for (int index = 0; index < Steps.Count; index++)
        {
            if (string.Equals(Steps[index].Path, path, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return null;
    }
}

/// <summary>流程模板的只读事实。</summary>
public sealed record FlowTemplateView(
    string Name,
    string? Description,
    IReadOnlyList<FlowStartPortView> StartPorts,
    IReadOnlyList<FlowStepView> Steps,
    IReadOnlyList<FlowGroupView> Groups,
    FlowImplementation Implementation)
{
    /// <summary>流程种类，如 graph、maf、code；未标注时为空，由展示层按实现标识推断。</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>处理该流程的流程实现显示名，未标注时为空。</summary>
    public string? Engine { get; init; }

    /// <summary>流程级的领域属性。</summary>
    public IReadOnlyList<FlowAttributeView> Attributes { get; init; } = [];
}

/// <summary>流程步骤：路径、标签、种类、状态、输入、输出与执行列表。</summary>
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

/// <summary>流程分组。</summary>
public sealed record FlowGroupView(
    string Path,
    string Label,
    IReadOnlyList<string> Members)
{
    /// <summary>父分组的路径，根级分组为空。</summary>
    public string? ParentGroupPath { get; init; }

    /// <summary>分组状态。</summary>
    public FlowItemState State { get; init; } = FlowItemState.Pending;

    /// <summary>分组类型名，模板视图使用。</summary>
    public string? TypeName { get; init; }

    /// <summary>分组输入端口，模板视图使用。</summary>
    public IReadOnlyList<FlowPortView> Inputs { get; init; } = [];

    /// <summary>分组输出端口。</summary>
    public IReadOnlyList<FlowPortView> Outputs { get; init; } = [];

    /// <summary>分组当前进展所属的实例标识。</summary>
    public string Instance { get; init; } = "root";

    /// <summary>分组已建立的实例标识，按建立顺序。</summary>
    public IReadOnlyList<string> Instances { get; init; } = [];

    /// <summary>分组的发布次数上限。</summary>
    public int MaxExecutions { get; init; } = int.MaxValue;

    /// <summary>分组已发布的次数。</summary>
    public int PublicationCount { get; init; }
}

/// <summary>一次执行。</summary>
public sealed record FlowExecutionView(
    int Id,
    ExecutionState State,
    string? Progress,
    IReadOnlyList<FlowPortView> Outputs)
{
    /// <summary>该节点上的轮次，从 1 起。</summary>
    public int Round { get; init; }

    /// <summary>本次执行所属的实例标识。</summary>
    public string Instance { get; init; } = "root";

    /// <summary>执行建立时刻。</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>执行启动时刻，未启动时为空。</summary>
    public DateTimeOffset? StartedAt { get; init; }

    /// <summary>执行收口时刻，未收口时为空。</summary>
    public DateTimeOffset? FinishedAt { get; init; }

    /// <summary>失败原因。</summary>
    public IReadOnlyList<ExecutionFailure> Failures { get; init; } = [];

    /// <summary>是否留下恢复数据。</summary>
    public bool HasRestoreData { get; init; }

    /// <summary>继续自的执行号，不是恢复执行时为空。</summary>
    public int? ContinuedFrom { get; init; }

    /// <summary>到给定时刻为止的已耗时。</summary>
    public TimeSpan ElapsedAt(DateTimeOffset now) => (FinishedAt ?? now) - (StartedAt ?? CreatedAt);
}

/// <summary>流程端口。</summary>
public sealed record FlowPortView(
    string Name,
    string Kind,
    string? Text,
    bool Fires = true)
{
    /// <summary>端口是否为运行期常量，文本即常量值。</summary>
    public bool Constant { get; init; }

    /// <summary>输入端口是否为静态配置，模板视图使用。</summary>
    public bool Static { get; init; }
}

/// <summary>开始端口。</summary>
public sealed record FlowStartPortView(
    string Name,
    string Kind,
    string? Description,
    string? Default,
    string? Value,
    FlowStartKind InputKind,
    string? HostInput)
{
    /// <summary>开始端口是否为运行期常量。</summary>
    public bool Constant { get; init; }
}

/// <summary>节点类型属性。</summary>
public sealed record FlowAttributeView(string Name, string Value);

/// <summary>绑定组内的一条来源绑定。</summary>
public sealed record FlowSourceLink(string Input, string Source);

/// <summary>步骤的一条来源绑定：一组目标输入与来源引用。</summary>
public sealed record FlowSourceBinding
{
    /// <summary>按绑定组建立来源绑定，组内至少一条绑定。</summary>
    public FlowSourceBinding(IReadOnlyList<FlowSourceLink> links)
    {
        if (links.Count == 0)
        {
            throw new ArgumentException("来源绑定组至少包含一条绑定。", nameof(links));
        }

        Links = [.. links];
    }

    /// <summary>组内的来源绑定。</summary>
    public IReadOnlyList<FlowSourceLink> Links { get; }

    /// <summary>一条绑定的展示文本：组内逐项写成 输入←来源，以顿号连接。</summary>
    public string Text => string.Join('、', Links.Select(link => $"{link.Input}←{link.Source}"));

    /// <summary>由单条输入与来源引用建立绑定组。</summary>
    public static FlowSourceBinding From(string input, string source) =>
        new([new FlowSourceLink(input, source)]);

    /// <inheritdoc/>
    public override string ToString() => Text;
}

/// <summary>执行产出到展示端口的映射。</summary>
public static class FlowExecutionOutputs
{
    /// <summary>文本产出使用的展示端口名。</summary>
    public const string ContentPort = "内容";

    /// <summary>把一次执行的产出映射为展示端口，没有产出时为空集合。</summary>
    public static IReadOnlyList<FlowPortView> Of(ExecutionOutput? output) => output switch
    {
        null => [],
        { Kind: ExecutionOutputKind.Content } content => [new FlowPortView(ContentPort, "Text", content.Content)],
        { Values: var values } => [.. values.Select(Port)],
    };

    private static FlowPortView Port(ExecutionOutputValue value) =>
        new(value.Port.Value, "Text", value.Text, value.Fires);
}
