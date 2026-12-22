using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>按一次执行创建工具函数与其工具面。每个 Llm 执行得到独立的函数集合。</summary>
public interface IToolFactory
{
    /// <summary>为一次执行创建全部工具函数与本轮工具面。</summary>
    ToolProvision Create(
        IExecutionRequestEntry requests,
        LlmExecutionParameters parameters);
}

/// <summary>一次执行的工具函数集合与本轮工具面路径。</summary>
/// <param name="Functions">本轮工具面内的工具函数。</param>
/// <param name="Paths">本轮模型可用的工具路径。</param>
public sealed record ToolProvision(
    IReadOnlyList<ToolFunction> Functions,
    IReadOnlyList<ToolPath> Paths);