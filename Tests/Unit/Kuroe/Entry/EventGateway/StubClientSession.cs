using ErrorOr;
using Kuroe.Application.Model;
using Kuroe.Transport.Client.Contract;

namespace Kuroe.EventGateway.Tests;

/// <summary>客户端会话替身：流程列表、任务提交与连接结果可由用例替换，并记录提交与释放。</summary>
internal sealed class StubClientSession(IReadOnlyList<FlowTemplateView>? flows = null) : IClientSession
{
    public FlowTemplateView[] FlowList { get; set; } = flows is null ? [] : [.. flows];

    public ErrorOr<IReadOnlyList<FlowTemplateView>>? FlowsResult { get; set; }

    public Func<FlowTemplateView, StartInputs, ErrorOr<TaskSnapshot>>? Submit { get; set; }

    public ErrorOr<ClientStartup>? ConnectResult { get; set; }

    public bool Disposed { get; private set; }

    public List<(FlowTemplateView Flow, StartInputs Inputs)> Submitted { get; } = [];

    public IClientTasks Tasks => throw new NotSupportedException();

    public IClientTaskActions Actions => new StubActions(this);

    public IClientPendingDelivery Delivery => throw new NotSupportedException();

    public IClientDialogue Dialogue => throw new NotSupportedException();

    public IClientFlows Flows => new StubFlows(this);

    public IClientCatalog Catalog => throw new NotSupportedException();

    public IClientSettings Settings => throw new NotSupportedException();

    public IClientTools Tools => throw new NotSupportedException();

    public StartupSummary Summary { get; } = new("示例模型", 0, 0, 1, 0);

    public DateTimeOffset Now => DateTimeOffset.UnixEpoch;

    public ClientConnectionState Connection => ClientConnectionState.Serverless;

    public event Action<ClientConnectionChange>? ConnectionChanged { add { } remove { } }

    public event Action? ResyncRequired { add { } remove { } }

    public event Action<ExecutionNotice>? NoticeReceived { add { } remove { } }

    public event Action<TaskId>? TaskChanged { add { } remove { } }

    public event Action<DialogueStreamUpdate>? StreamChanged { add { } remove { } }

    public event Action<DialogueTurnArrival>? TurnCompleted { add { } remove { } }

    public Task<ErrorOr<ClientStartup>> ConnectAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(ConnectResult ?? new ClientStartup(Summary, [], [], Now));

    public ValueTask DisposeAsync()
    {
        Disposed = true;

        return ValueTask.CompletedTask;
    }

    private ErrorOr<TaskSnapshot> SubmitCore(FlowTemplateView flow, StartInputs inputs)
    {
        Submitted.Add((flow, inputs));

        return Submit?.Invoke(flow, inputs)
            ?? new TaskSnapshot(
                new TaskId("0123456789abcdef0123456789abcdef"),
                "示例任务",
                inputs,
                new FlowView(flow.Name, flow.Kind, flow.Description, [], [], [], flow.Implementation),
                TaskState.Running,
                0,
                [],
                Now,
                Now);
    }

    private sealed class StubFlows(StubClientSession owner) : IClientFlows
    {
        public Task<ErrorOr<IReadOnlyList<FlowTemplateView>>> AllAsync(CancellationToken cancellationToken = default)
        {
            if (owner.FlowsResult is { } result)
            {
                return Task.FromResult(result);
            }

            return Task.FromResult<ErrorOr<IReadOnlyList<FlowTemplateView>>>(owner.FlowList);
        }

        public Task<ErrorOr<Success>> ReloadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<ErrorOr<Success>>(Result.Success);

        public Task<ErrorOr<FlowImportView>> ImportAsync(string source, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ErrorOr<FlowImportView>> ImportContentAsync(string fileName, byte[] content, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubActions(StubClientSession owner) : IClientTaskActions
    {
        public Task<ErrorOr<TaskSnapshot>> SubmitAsync(
            FlowTemplateView flow,
            StartInputs inputs,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(owner.SubmitCore(flow, inputs));

        public Task<ErrorOr<Success>> PauseAsync(TaskId task, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ErrorOr<Success>> ResumeTaskAsync(TaskId task, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ErrorOr<Success>> StopTaskAsync(TaskId task, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ErrorOr<Success>> RenameAsync(TaskId task, string title, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ErrorOr<IReadOnlyList<TaskId>>> ClearSettledAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ErrorOr<Success>> StopExecutionAsync(ExecutionId execution, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
