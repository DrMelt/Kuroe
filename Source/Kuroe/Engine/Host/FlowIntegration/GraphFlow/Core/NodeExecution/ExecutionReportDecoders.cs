using ErrorOr;
using Kuroe.Host.Ability.Runner.Approval;
using Kuroe.Host.Ability.Runner.Command;
using Kuroe.Host.Ability.Runner.File;
using Kuroe.Host.Ability.Runner.Input;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;

/// <summary>内置执行器的报告解码器装配：把六种执行器身份的报告解码器登记进解码目录，
/// 流程装配结束时按全部流程模板的步骤执行器身份校验目录。</summary>
public static class ExecutionReportDecoders
{
    /// <summary>按执行器身份登记内置解码器。</summary>
    /// <param name="reportDecoders">执行报告解码目录。</param>
    public static ErrorOr<Success> Register(ExecutionReportDecoderCatalog reportDecoders)
    {
        IExecutionReportDecoder[] decoders =
        [
            new LlmExecutionReportDecoder(),
            new CommandExecutionReportDecoder(),
            new FileReadExecutionReportDecoder(),
            new FileWriteExecutionReportDecoder(),
            new InputExecutionReportDecoder(),
            new ApprovalExecutionReportDecoder(),
        ];

        foreach (IExecutionReportDecoder decoder in decoders)
        {
            ErrorOr<Success> registered = reportDecoders.Register(decoder);
            if (registered.IsError)
            {
                return registered.ErrorsOrEmptyList;
            }
        }

        return Result.Success;
    }

    /// <summary>按全部流程模板的步骤执行器身份校验解码目录，缺少解码器时一次给出全部缺失身份。</summary>
    /// <param name="reportDecoders">执行报告解码目录。</param>
    /// <param name="templates">已完成装配的流程模板。</param>
    public static ErrorOr<Success> Verify(
        ExecutionReportDecoderCatalog reportDecoders,
        IReadOnlyList<FlowTemplateView> templates) =>
        reportDecoders.Verify(templates
            .SelectMany(template => template.Steps)
            .Select(step => step.Executor));
}
