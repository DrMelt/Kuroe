namespace Kuroe.FlowDescription.Definition.Contract.Nodes;

/// <summary>执行配置：执行节点的产出模式、执行上限与输出校验规则声明。能力与措辞等类型专属声明由节点类型与参数承载。
/// 规则只挂在执行配置上，容器与引用条目结构上无法携带。</summary>
public sealed record ExecutableSpec
{
    /// <summary>执行次数上限的默认值。</summary>
    public const int DefaultMaxExecutions = 100;

    /// <summary>产出模式：逐次发布或首次发布后冻结。未写时逐次发布。</summary>
    public NodeEmission Emission { get; init; } = NodeEmission.Repeated;

    /// <summary>同一执行路径的最高执行次数，达到后不再启动新执行。未写时取默认值。</summary>
    public int? MaxExecutions { get; init; }

    /// <summary>输出校验规则表：未写时没有规则。只承载声明，规则成立与端口产出方由校验与运行期判定。</summary>
    public OutputValidation? OutputValidation { get; init; }
}