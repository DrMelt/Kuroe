using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>任务详情的状态查询工具。只读，不产生状态改动。</summary>
public sealed class TaskDetailKuroeInfoTool
{
    private readonly ITaskReader _registry;
    private readonly TaskInfoView _view;

    /// <summary>查看任务详情的函数定义。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("KuroeInfo/GetTask"),
        $"查看指定用户任务的详情：目标、流程、执行节点状态与执行列表。执行列表最多 {KuroeInfoOutputLimit.Executions} 条，开始输入与待处理提问按上限截断。",
        ToolInputSchema.FromType(KuroeInfoToolJson.Default.GetTaskInput),
        KuroeInfoToolJson.Default.TaskDetailData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用任务索引与时间来源建立工具。</summary>
    public TaskDetailKuroeInfoTool(ITaskReader registry, TimeProvider time, ExecutionPresentationCatalog presentations)
    {
        _registry = registry;
        _view = new TaskInfoView(time, presentations);
        Function = ToolFunction.Bind(Definition, KuroeInfoToolJson.Default.GetTaskInput, Show);
    }

    /// <summary>按任务号查看详情，任务号非法或不存在时返回拒绝错误。</summary>
    private ErrorOr<ToolPayload> Show(GetTaskInput input)
    {
        if (string.IsNullOrWhiteSpace(input.TaskId))
        {
            return ToolErrors.Argument("任务号不能为空。");
        }

        ErrorOr<TaskSnapshot> found = _registry.FindByReference(input.TaskId.Trim());
        if (found.IsError)
        {
            return found.ErrorsOrEmptyList;
        }

        return ToolDataJson.Payload(_view.TaskDetail(found.Value), KuroeInfoToolJson.Default.TaskDetailData);
    }
}