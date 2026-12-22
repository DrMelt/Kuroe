using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Maf.Definition;

/// <summary>端口模式：普通、触发门控或任务内常量。</summary>
public enum MafPortMode
{
    /// <summary>普通端口。</summary>
    Plain,

    /// <summary>触发端口，取值携带触发位。</summary>
    Trigger,

    /// <summary>常量端口，值在任务内确定一次。</summary>
    Constant,
}

/// <summary>触发条件：来源触发位满足或取反后满足。</summary>
public enum MafTriggerCondition
{
    /// <summary>触发位为真时放行。</summary>
    Positive,

    /// <summary>触发位为假时放行。</summary>
    Negative,
}

/// <summary>步骤的产出模式：逐次发布或首次发布后冻结。</summary>
public enum MafEmission
{
    /// <summary>每次执行都发布一次产出。</summary>
    Repeated,

    /// <summary>首次成功发布后冻结，不再执行。</summary>
    Once,
}

/// <summary>执行步骤的输出端口计划：名字、取值种类、触发标记与是否要求交回。</summary>
public sealed record MafOutputPort(
    PortName Name,
    ExecutionPortKind Kind,
    bool Trigger = false,
    bool Required = true)
{
    /// <summary>端口产出方，默认由执行契约交回。</summary>
    public ExecutionOutputOrigin Origin { get; init; } = ExecutionOutputOrigin.Contract;
    /// <summary>端口是否为运行期常量。</summary>
    public bool Constant { get; init; }

    /// <summary>端口固定值，未给出时为空。</summary>
    public string? Value { get; init; }

    /// <summary>端口承载内容的说明，未写时为空。</summary>
    public string? Description { get; init; }

    /// <summary>端口类型名，展示使用。</summary>
    public string? TypeName { get; init; }
}

/// <summary>输入端口声明与来源的展示形状。</summary>
public sealed record MafInputPort(
    PortName Name,
    ExecutionPortKind Kind,
    bool Required,
    bool Static,
    bool Trigger,
    string? DefaultText,
    string? Source,
    string? Description)
{
    /// <summary>端口类型名，展示使用。</summary>
    public string? TypeName { get; init; }
}

/// <summary>节点类型提供的展示属性。</summary>
public sealed record MafNodeAttributeEntry(string Name, string Value);