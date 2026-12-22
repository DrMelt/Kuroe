using Kuroe.Cli.CommandGroup;
using Kuroe.Cli.Tests.Support;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Flow.Record.Contract;
using Kuroe.Flow.Graph.Contract.Graph.Record;
using Kuroe.Kernel.TaskModel.Persistence.FileSystem.Contract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Cli.Tests.Persistence;

/// <summary>run 写存档并占用租约，退出时收口存档并释放租约。</summary>
public sealed class RunArchiveTests
{
    [Fact(DisplayName = "完成的运行写入存档并在关闭时释放租约")]
    public async Task DoneRunWritesTheArchiveAndReleasesTheLeaseOnShutdown()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.Done);
        RunCommand command = new(environment.Session, new CliOutput(new StringWriter(), new StringWriter()));

        int code = await command.RunAsync("默认", "graph", null, ["目标=目标"]);

        Assert.Equal(ExitCodes.Success, code);
        TaskId id = Assert.Single(environment.Session.Registry.Snapshots()).Id;
        string records = KuroePaths.At(environment.Root).RecordsDirectory;
        string recordFile = Path.Combine(records, $"{id.Value}.json");
        Assert.True(environment.Files.FileExists(recordFile), $"{recordFile} 不存在。");

        ITaskLeaseStore probe = environment.Leases.Create(records);
        probe.TryAcquire(id).AssertErrorCode(FlowErrorCodes.TaskLease);

        await environment.Session.Tasks.ShutdownAsync();

        Assert.False(probe.TryAcquire(id).IsError);
        TaskRecord record = Flow.TestSupport.TaskRecordCodecs.Codec().Read(environment.Files.ReadText(recordFile)).ThrowIfError();
        Assert.Equal(id, record.Identity.Id);
        Assert.True(record.Completed);
    }

    [Fact(DisplayName = "阻塞的运行存档未完成任务")]
    public async Task BlockedRunArchivesTheUnfinishedTask()
    {
        await using CliEnvironment environment = CliEnvironment.Create(CliFlows.Blocked);
        RunCommand command = new(environment.Session, new CliOutput(new StringWriter(), new StringWriter()));

        int code = await command.RunAsync("默认", "graph", null, ["目标=目标"]);

        Assert.Equal(ExitCodes.Blocked, code);
        TaskId id = Assert.Single(environment.Session.Registry.Snapshots()).Id;
        await environment.Session.Tasks.ShutdownAsync();
        string recordFile = Path.Combine(KuroePaths.At(environment.Root).RecordsDirectory, $"{id.Value}.json");
        TaskRecord record = Flow.TestSupport.TaskRecordCodecs.Codec().Read(environment.Files.ReadText(recordFile)).ThrowIfError();

        Assert.False(record.Completed);
        Assert.Contains(State(record).Nodes, node => node is ExecutableNodeRecord { Common.Block: not null });
    }

    private static GraphFlowStateRecord State(TaskRecord record) =>
        Assert.IsType<GraphFlowStateRecord>(record.Flow.State);
}