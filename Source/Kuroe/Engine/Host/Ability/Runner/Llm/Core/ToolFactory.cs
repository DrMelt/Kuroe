using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>按一次执行创建工具函数与其工具面。每个 Llm 执行得到独立的函数集合与执行结束后释放的资源。</summary>
public interface IToolFactory
{
    /// <summary>为一次执行创建全部工具函数与本轮工具面，可能连接动态工具来源；失败时返回错误，成功时由执行结束释放资源。</summary>
    ValueTask<ErrorOr<ToolProvision>> CreateAsync(
        IExecutionRequestEntry requests,
        LlmExecutionParameters parameters,
        CancellationToken cancellationToken = default);
}

/// <summary>一次执行的工具函数集合、本轮工具面路径与执行结束后释放的资源。</summary>
/// <param name="Functions">本轮工具面内的工具函数。</param>
/// <param name="Paths">本轮模型可用的工具路径。</param>
public sealed record ToolProvision(
    IReadOnlyList<ToolFunction> Functions,
    IReadOnlyList<ToolPath> Paths)
{
    /// <summary>执行结束后要释放的资源，例如动态工具的连接；没有资源时为空。</summary>
    public IAsyncDisposable? Disposal { get; init; }
}
