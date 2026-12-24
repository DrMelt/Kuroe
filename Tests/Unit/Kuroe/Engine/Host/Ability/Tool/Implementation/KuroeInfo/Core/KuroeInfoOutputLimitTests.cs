using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo.Tests;

/// <summary>KuroeInfo 查询结果的输出上限：任务、执行、输入、过程记录与失败说明。</summary>
public sealed class KuroeInfoOutputLimitTests
{
    [Fact(DisplayName = "任务列表按上限截断并给出总数")]
    public void ListTasksTruncatesAtTheLimit()
    {
        int count = KuroeInfoOutputLimit.Tasks + 1;
        FakeTaskReader reader = new([.. Enumerable.Range(1, count).Select(Task)]);
        TaskListKuroeInfoTool tool = new(reader);

        JsonElement data = Data(tool.Function);

        Assert.Equal(KuroeInfoOutputLimit.Tasks, data.GetProperty("tasks").GetArrayLength());
        Assert.Equal(count, data.GetProperty("totalTasks").GetInt32());
        Assert.True(data.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "任务详情按上限截断执行、开始输入与待处理提问")]
    public void GetTaskTruncatesExecutionsInputsAndQuestions()
    {
        TaskSnapshot task = Task(1) with
        {
            Inputs = new StartInputs(
                new PortName("目标"),
                new string('a', KuroeInfoOutputLimit.InputCharacters + 1)),
            Pending =
            [
                new PendingStepView(
                    "节点",
                    PendingStepKind.Input,
                    new string('q', KuroeInfoOutputLimit.QuestionCharacters + 1)),
            ],
            Executions =
            [
                .. Enumerable.Range(1, KuroeInfoOutputLimit.Executions + 1)
                    .Select(index => Execution(task: null, index)),
            ],
        };
        FakeTaskReader reader = new([task]);
        TaskDetailKuroeInfoTool tool = new(reader, TestTime.Clock(), new ExecutionReportDecoderCatalog());

        JsonElement data = Data(tool.Function, ("taskId", task.Id.Value));

        Assert.Equal(KuroeInfoOutputLimit.Executions, data.GetProperty("executions").GetArrayLength());
        Assert.Equal(KuroeInfoOutputLimit.Executions + 1, data.GetProperty("totalExecutions").GetInt32());
        Assert.True(data.GetProperty("executionsTruncated").GetBoolean());
        Assert.Equal(
            new string('a', KuroeInfoOutputLimit.InputCharacters),
            data.GetProperty("inputs").EnumerateArray().First().GetProperty("text").GetString());
        Assert.True(data.GetProperty("inputs").EnumerateArray().First()
            .GetProperty("truncated").GetBoolean());
        Assert.Equal(
            new string('q', KuroeInfoOutputLimit.QuestionCharacters),
            data.GetProperty("pending").EnumerateArray().First().GetProperty("question").GetString());
        Assert.True(data.GetProperty("pending").EnumerateArray().First()
            .GetProperty("questionTruncated").GetBoolean());
    }

    private static JsonElement Data(ToolFunction function, params (string Name, object? Value)[] values) =>
        function.Invoke(new ToolCallArguments(
            values.ToDictionary(value => value.Name, value => value.Value)))
        .Value.Data;

    private static TaskSnapshot Task(int index)
    {
        DateTimeOffset at = DateTimeOffset.UnixEpoch.AddMinutes(index);
        TaskId id = new(index);
        FlowView view = new(
            "默认",
            "Graph",
            null,
            [],
            [],
            [],
            new FlowImplementation("test"));

        return new TaskSnapshot(
            id,
            $"任务 {index}",
            new StartInputs(new PortName("目标"), "目标"),
            view,
            TaskState.Done,
            0,
            [],
            at,
            at);
    }

    [Fact(DisplayName = "执行详情截断过程记录、输入与失败说明")]
    public void GetExecutionTruncatesProcessInputsAndFailure()
    {
        ExecutionSnapshot execution = Execution(Task(1), 1) with
        {
            Failures = [new ExecutionFailure("Test.Failure", new string('f', KuroeInfoOutputLimit.FailureCharacters + 1))],
        };
        TaskSnapshot task = Task(1) with
        {
            RecordEntries =
            [
                .. Enumerable.Range(1, KuroeInfoOutputLimit.ProcessRecordEntries + 2)
                    .Select(_ => new ProcessRecordEntry(
                        TestTime.At,
                        ProcessRecordLevel.Information,
                        "记录",
                        new string('j', KuroeInfoOutputLimit.ProcessRecordCharacters + 1),
                        execution.Id)),
            ],
        };
        FakeTaskReader reader = new([task with { Executions = [execution] }]);
        ExecutionDetailKuroeInfoTool tool = new(reader, TestTime.Clock(), new ExecutionReportDecoderCatalog());

        JsonElement data = Data(tool.Function, ("executionId", execution.Id.Value.ToString()));

        JsonElement process = data.GetProperty("process");
        Assert.Equal(2, process.GetProperty("dropped").GetInt32());
        Assert.Equal(KuroeInfoOutputLimit.ProcessRecordEntries, process.GetProperty("entries").GetArrayLength());
        Assert.Equal(
            new string('j', KuroeInfoOutputLimit.ProcessRecordCharacters),
            process.GetProperty("entries").EnumerateArray().First().GetProperty("text").GetString());
        Assert.True(process.GetProperty("entries").EnumerateArray().First()
            .GetProperty("truncated").GetBoolean());
        Assert.Equal(
            new string('i', KuroeInfoOutputLimit.OneLineCharacters),
            data.GetProperty("inputs").EnumerateArray().First().GetProperty("text").GetString());
        Assert.True(data.GetProperty("inputs").EnumerateArray().First()
            .GetProperty("truncated").GetBoolean());
        Assert.Equal(
            new string('f', KuroeInfoOutputLimit.FailureCharacters),
            data.GetProperty("failure").GetString());
        Assert.True(data.GetProperty("failureTruncated").GetBoolean());
    }

    [Fact(DisplayName = "执行详情按上限截断执行器摘要字段值")]
    public void GetExecutionTruncatesSummaryFieldValues()
    {
        string longValue = new('s', KuroeInfoOutputLimit.SummaryValueCharacters + 1);
        ExecutionSnapshot execution = Execution(Task(1), 1);
        TaskSnapshot task = Task(1) with { Executions = [execution] };
        FakeTaskReader reader = new([task]);
        ExecutionReportDecoderCatalog decoders = new();
        decoders.Register(new LongSummaryDecoder(execution.Request.Executor, longValue));
        ExecutionDetailKuroeInfoTool tool = new(reader, TestTime.Clock(), decoders);

        JsonElement data = Data(tool.Function, ("executionId", execution.Id.Value.ToString()));

        JsonElement summary = data.GetProperty("summary");
        JsonElement field = Assert.Single(summary.EnumerateArray());
        Assert.Equal("摘要", field.GetProperty("name").GetString());
        Assert.Equal(new string('s', KuroeInfoOutputLimit.SummaryValueCharacters), field.GetProperty("value").GetString());
    }

    private sealed class LongSummaryDecoder(ExecutorIdentity executor, string value) : IExecutionReportDecoder
    {
        public ExecutorIdentity Executor => executor;

        public ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot) =>
            new ExecutionReportData(executor, "test", ExecutionReportPhase.Succeeded, [], null);

        public ErrorOr<ExecutionReportData?> Summary(ExecutionSnapshot snapshot) =>
            new ExecutionReportData(
                executor,
                "test",
                ExecutionReportPhase.Succeeded,
                [new ExecutionReportField("摘要", new ExecutionReportValue.Text(value))],
                null);
    }

    private static ExecutionSnapshot Execution(TaskSnapshot? task, int index)
    {
        ExecutionId id = new(index);
        ExecutionOwnerId owner = new(task?.Id.Value ?? "0");
        ExecutionInputValue input = new(
            new ExecutionPortName("输入"),
            new string('i', KuroeInfoOutputLimit.OneLineCharacters + 1),
            null);
        ExecutionRequest request = new(
            owner,
            new ExecutionStepId("节点"),
            new ExecutorIdentity("test"),
            [],
            [input],
            []);

        return new ExecutionSnapshot(
            id,
            request,
            ExecutionState.Succeeded,
            string.Empty,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            [],
            ExecutionData.Empty,
            ExecutionOutputState.Empty,
            null);
    }

    private sealed class FakeTaskReader(IReadOnlyList<TaskSnapshot> tasks) : ITaskReader
    {
        public ErrorOr<TaskSnapshot> Find(TaskId id) =>
            tasks.FirstOrDefault(task => task.Id == id) is { } task
                ? task
                : Error.NotFound(FlowErrorCodes.TaskNotFound, $"没有任务 {id.DisplayKey}。");

        public ErrorOr<TaskSnapshot> FindByReference(string reference) =>
            tasks.FirstOrDefault(task => task.Id.MatchesShort(reference)) is { } task
                ? task
                : Error.NotFound(FlowErrorCodes.TaskNotFound, $"没有任务 {reference}。");

        public ErrorOr<ExecutionSnapshot> FindExecution(ExecutionId id) =>
            tasks.SelectMany(task => task.Executions).FirstOrDefault(execution => execution.Id == id) is { } execution
                ? execution
                : Error.NotFound(FlowErrorCodes.ExecutionNotFound, $"没有执行 {id}。");

        public ErrorOr<(TaskSnapshot Task, ExecutionSnapshot Execution)> FindOwnedExecution(ExecutionId id)
        {
            foreach (TaskSnapshot task in tasks)
            {
                if (task.Executions.FirstOrDefault(execution => execution.Id == id) is { } execution)
                {
                    return (task, execution);
                }
            }

            return Error.NotFound(FlowErrorCodes.ExecutionNotFound, $"没有执行 {id}。");
        }

        public IReadOnlyList<TaskSnapshot> Snapshots() => tasks;

        public IReadOnlyList<TaskSummary> Summaries() =>
            [.. tasks.Select(task => new TaskSummary(
                task.Id,
                task.Title,
                task.View.Name,
                task.State,
                task.LiveExecutions,
                task.ProgressSteps,
                task.TotalSteps,
                task.Pending.Count,
                task.CreatedAt,
                task.LastActivityAt))];

        public IReadOnlyList<ExecutionSnapshot> LiveExecutions() => [];
    }
}
