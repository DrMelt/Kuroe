using ErrorOr;

namespace Kuroe.Host.FlowIntegration.Library;

/// <summary>流程实现的目标编译失败来源：按流程名给出实现侧不可用的流程，并给出文档级编译错误。</summary>
public interface IFlowImplementationFailures
{
    /// <summary>不可用流程：流程名与目标编译错误，按流程顺序。</summary>
    IReadOnlyList<FlowFailure> Failures { get; }

    /// <summary>文档级编译错误：整份流程文档无法进入逐流程编译时的原因。</summary>
    IReadOnlyList<Error> DocumentErrors { get; }
}
