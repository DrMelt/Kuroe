using Kuroe.Kernel.TaskModel.Persistence.Serialization.Json;
using Kuroe.Kernel.TaskModel.Persistence.FileSystem;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Integration.Tests.Persistence;

/// <summary>存档文件随任务清理一起删除。存档落在内存文件访问上。</summary>
public sealed class TaskRecordCleanupTests : IDisposable
{
    private static readonly TaskRecordCodec Codec = Flow.TestSupport.TaskRecordCodecs.Codec();
    private readonly TestEnvironment _environment = TestEnvironment.Create(persistTasks: true);

    [Fact(DisplayName = "清理已收口任务删除存档")]
    public async Task ClearSettledTasksDeletesRecords()
    {
        TaskId id = _environment.Submit("清理任务");
        await _environment.SettleAsync(id);
        string directory = _environment.PathOf(".kuroe", "tasks", ".records");
        FileTaskRecordStore store = new(directory, Codec, _environment.Files);
        await _environment.Records.FlushAsync(id);
        Assert.Contains(store.ReadAll().Records, record => record.Identity.Id == id);

        _environment.Tasks.ClearSettled().ThrowIfError();

        Assert.DoesNotContain(store.ReadAll().Records, record => record.Identity.Id == id);
        string recordFile = Path.Combine(directory, $"{id.Value}{Codec.FileExtension}");
        Assert.False(_environment.FileExists(recordFile), $"{recordFile} 不应存在。");
    }

    public void Dispose() => _environment.Dispose();
}
