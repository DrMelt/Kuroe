using Kuroe.Flow.Record.Contract;
using Kuroe.Flow.Graph.Contract.Graph.Record;
using Kuroe.Kernel.TaskModel.Runtime;
using Kuroe.Kernel.TaskModel.Runtime.Persistence;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Integration.Tests.Persistence;

/// <summary>任务存档捕获：身份来自任务，调度种子由调用方给出。</summary>
public sealed class TaskRecordCaptureTests : IDisposable
{
    private readonly TestEnvironment _environment = TestEnvironment.Create(TestFlows.InputFlow, persistTasks: true);

    [Fact(DisplayName = "存档捕获使用待处理步骤")]
    public void CaptureUsesThePendingStep()
    {
        TaskId id = _environment.Submit("捕获存档");
        _environment.Wait(id, _ => _environment.Awaiting(id));
        WorkTask task = _environment.Registry.Find(id).ThrowIfError();

        TaskRecord record = new TaskRecordCapture(task)
            .CaptureRecord()
            .ThrowIfError();

        Assert.Equal(id, record.Identity.Id);
        Assert.NotEmpty(State(record).Nodes);
    }

    [Fact(DisplayName = "存档捕获保留已发布端口历史")]
    public void CaptureRetainsPublishedPortHistory()
    {
        using TestEnvironment environment = TestEnvironment.Create(persistTasks: true);
        TaskId id = environment.Submit("捕获端口历史");
        environment.Settle(id);
        WorkTask task = environment.Registry.Find(id).ThrowIfError();

        TaskRecord record = new TaskRecordCapture(task)
            .CaptureRecord()
            .ThrowIfError();

        Assert.NotEmpty(State(record).Ports);
        Assert.Contains(
            State(record).Nodes.OfType<ExecutableNodeRecord>(),
            node => node.Common.ActivePublicationRevision is not null);
        Assert.All(State(record).Ports, port => Assert.NotEqual(default, port.At));
    }

    [Fact(DisplayName = "存档捕获保留成功执行的执行数据")]
    public void CaptureRetainsExecutionDataOfASuccessfulExecution()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow, persistTasks: true);
        environment.Runner.Payloads.Add(new Kuroe.Kernel.Execution.Contract.Data.ExecutionPayload("test", "data"));
        TaskId id = environment.Submit("保留执行数据");
        environment.Settle(id);
        WorkTask task = environment.Registry.Find(id).ThrowIfError();

        TaskRecord record = new TaskRecordCapture(task)
            .CaptureRecord()
            .ThrowIfError();

        Assert.Contains(
            record.Executions,
            execution => execution.State == ExecutionState.Succeeded && execution.Data.Find("test") is not null);
    }

    private static GraphFlowStateRecord State(TaskRecord record) =>
        Assert.IsType<GraphFlowStateRecord>(record.Flow.State);

    public void Dispose() => _environment.Dispose();
}