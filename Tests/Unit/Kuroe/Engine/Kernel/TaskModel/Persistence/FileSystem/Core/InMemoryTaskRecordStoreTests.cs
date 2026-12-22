using Kuroe.Kernel.TaskModel.Persistence.FileSystem.Contract;
using Kuroe.Flow.TestSupport;

namespace Kuroe.Kernel.TaskModel.Persistence.FileSystem.Tests;

/// <summary>用内存存储验证任务存档存储契约。</summary>
public sealed class InMemoryTaskRecordStoreTests : TaskRecordStoreContractTests
{
    protected override ITaskRecordStore CreateStore() => new InMemoryTaskRecordStore();

    protected override void InjectReadFailure(ITaskRecordStore store, TaskStoreFailure failure) =>
        ((InMemoryTaskRecordStore)store).AddFailure(failure);
}
