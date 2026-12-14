using ErrorOr;
using Kuroe.Host.Ability.Runner.Approval;
using Kuroe.Host.Ability.Runner.Command;
using Kuroe.Host.Ability.Runner.File;
using Kuroe.Host.Ability.Runner.Input;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;

/// <summary>内置执行器的表现提供者装配：把六种执行器身份的表现提供者登记进执行表现目录，
/// 流程装配结束时按全部流程模板的步骤执行器身份校验目录。
/// 同一身份重复登记或模板里的执行器身份缺少提供者都使装配失败，不补默认提供者也不跳过未识别身份。</summary>
public static class FlowExecutionPresentations
{
    /// <summary>按执行器身份登记内置提供者。</summary>
    /// <param name="presentations">执行表现目录。</param>
    public static ErrorOr<Success> Register(ExecutionPresentationCatalog presentations)
    {
        IExecutionPresentationProvider[] providers =
        [
            new LlmExecutionPresentationProvider(),
            new CommandExecutionPresentationProvider(),
            new FileReadExecutionPresentationProvider(),
            new FileWriteExecutionPresentationProvider(),
            new InputExecutionPresentationProvider(),
            new ApprovalExecutionPresentationProvider(),
        ];

        foreach (IExecutionPresentationProvider provider in providers)
        {
            ErrorOr<Success> registered = presentations.Register(provider);
            if (registered.IsError)
            {
                return registered.ErrorsOrEmptyList;
            }
        }

        return Result.Success;
    }

    /// <summary>按全部流程模板的步骤执行器身份校验执行表现目录，缺少提供者时一次给出全部缺失身份。</summary>
    /// <param name="presentations">执行表现目录。</param>
    /// <param name="templates">已完成装配的流程模板。</param>
    public static ErrorOr<Success> Verify(
        ExecutionPresentationCatalog presentations,
        IReadOnlyList<FlowTemplateView> templates) =>
        presentations.Verify(templates
            .SelectMany(template => template.Steps)
            .Select(step => step.Executor));
}