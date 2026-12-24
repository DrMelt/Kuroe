using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo.Tests;

/// <summary>任务查询工具：空目录提示、未知任务与非法执行号的拒绝。</summary>
public sealed class TaskKuroeInfoToolTests
{
    [Fact(DisplayName = "没有任务时任务清单打印提示")]
    public void ListTasksWithoutTasksPrintsAHint()
    {
        TaskListKuroeInfoTool tool = new(new FakeTaskReader());

        JsonElement data = tool.Function
            .Invoke(new ToolCallArguments(new Dictionary<string, object?>()))
            .Value.Data;
        Assert.Empty(data.GetProperty("tasks").EnumerateArray());
    }

    [Fact(DisplayName = "任务查询报告缺失任务")]
    public void GetTaskReportsAMissingTask()
    {
        TaskDetailKuroeInfoTool tool = new(new FakeTaskReader(), TestTime.Clock(), new ExecutionReportDecoderCatalog());

        Assert.Contains("没有任务 x", Call(tool.Function, ("taskId", "x")), StringComparison.Ordinal);
        Assert.Contains("没有任务 99", Call(tool.Function, ("taskId", "99")), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "执行查询报告实参错误")]
    public void GetExecutionReportsBadArguments()
    {
        ExecutionDetailKuroeInfoTool tool = new(new FakeTaskReader(), TestTime.Clock(), new ExecutionReportDecoderCatalog());

        Assert.Contains("参数 executionId 要是整数", Call(tool.Function, ("executionId", "x")), StringComparison.Ordinal);
        Assert.Contains("缺少参数 executionId", Call(tool.Function), StringComparison.Ordinal);
        Assert.Contains("参数 executionId 要从 1 起", Call(tool.Function, ("executionId", 0)), StringComparison.Ordinal);
        Assert.Contains("没有执行", Call(tool.Function, ("executionId", "99")), StringComparison.Ordinal);
        Assert.Contains("没有执行", Call(tool.Function, ("executionId", 99)), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "执行查询把执行号声明为必填整数")]
    public void GetExecutionDeclaresExecutionIdAsARequiredInteger()
    {
        JsonElement schema = ExecutionDetailKuroeInfoTool.Definition.InputSchema.Json;
        JsonElement executionId = schema.GetProperty("properties").GetProperty("executionId");

        Assert.Equal("integer", executionId.GetProperty("type").GetString());
        Assert.Contains(
            "executionId",
            schema.GetProperty("required").EnumerateArray().Select(value => value.GetString()));
    }

    private static string Call(ToolFunction function, params (string Name, object? Value)[] values) =>
        ToolResult.Render(function.Invoke(new ToolCallArguments(
            values.ToDictionary(value => value.Name, value => value.Value))));

    private sealed class FakeTaskReader : ITaskReader
    {
        public ErrorOr<TaskSnapshot> Find(TaskId id) =>
            Error.NotFound(FlowErrorCodes.TaskNotFound, $"没有任务 {id.DisplayKey}。");

        public ErrorOr<TaskSnapshot> FindByReference(string reference) =>
            Error.NotFound(FlowErrorCodes.TaskNotFound, $"没有任务 {reference}。");

        public ErrorOr<ExecutionSnapshot> FindExecution(ExecutionId id) =>
            Error.NotFound(FlowErrorCodes.ExecutionNotFound, $"没有执行 {id}。");

        ErrorOr<(TaskSnapshot Task, ExecutionSnapshot Execution)> ITaskReader.FindOwnedExecution(ExecutionId id) =>
            Error.NotFound(FlowErrorCodes.ExecutionNotFound, $"没有执行 {id}。");

        public IReadOnlyList<TaskSnapshot> Snapshots() => [];

        public IReadOnlyList<TaskSummary> Summaries() => [];

        public IReadOnlyList<ExecutionSnapshot> LiveExecutions() => [];
    }
}
