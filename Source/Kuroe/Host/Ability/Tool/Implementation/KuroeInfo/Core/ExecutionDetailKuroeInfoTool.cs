using ErrorOr;
using ExecutionSnapshot = Kuroe.Kernel.Execution.Contract.State.ExecutionSnapshot;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>执行详情的状态查询工具。只读，不产生状态改动。</summary>
public sealed class ExecutionDetailKuroeInfoTool
{
    private const string ExecutionIdName = "executionId";

    private readonly ITaskReader _registry;
    private readonly TaskInfoView _view;

    /// <summary>查看执行详情的函数定义。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("KuroeInfo/GetExecution"),
        $"查看指定用户任务的执行详情：请求用量、输入取值与执行过程。过程记录最多 {KuroeInfoOutputLimit.ProcessRecordEntries} 条，单条文本、输入与失败说明按上限截断。",
        ToolInputSchema.FromType(KuroeInfoToolJson.Default.GetExecutionInput),
        KuroeInfoToolJson.Default.ExecutionDetailData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用任务索引与时间来源建立工具。</summary>
    public ExecutionDetailKuroeInfoTool(ITaskReader registry, TimeProvider time, ExecutionPresentationCatalog presentations)
    {
        _registry = registry;
        _view = new TaskInfoView(time, presentations);
        Function = ToolFunction.Bind(Definition, KuroeInfoToolJson.Default.GetExecutionInput, Show);
    }

    /// <summary>按执行号查看详情，执行号非法或不存在时返回拒绝错误。</summary>
    private ErrorOr<ToolPayload> Show(GetExecutionInput input)
    {
        int id = input.ExecutionId;
        if (id < 1)
        {
            return ToolErrors.Argument($"参数 {ExecutionIdName} 要从 1 起，收到 {id}。");
        }

        ErrorOr<(TaskSnapshot Task, ExecutionSnapshot Execution)> found =
            _registry.FindOwnedExecution(new ExecutionId(id));
        if (found.IsError)
        {
            return found.ErrorsOrEmptyList;
        }

        return ToolDataJson.Payload(
            _view.ExecutionDetail(found.Value.Task, found.Value.Execution),
            KuroeInfoToolJson.Default.ExecutionDetailData);
    }
}