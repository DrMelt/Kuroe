using Kuroe.Host.Ability.Tool.Surface.Contract.Tools;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>按一次执行创建工具函数。每个 Llm 执行得到独立的函数集合。</summary>
public interface IToolFactory
{
    /// <summary>为一次执行创建全部工具函数。</summary>
    IReadOnlyList<ToolFunction> Create(
        IExecutionRequestEntry requests,
        LlmExecutionParameters parameters);
}