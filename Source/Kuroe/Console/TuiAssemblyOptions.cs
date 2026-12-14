using FileSystem.Contract;
using Kuroe.Kernel.TaskModel.Persistence.FileSystem.Contract;

namespace Kuroe.Console;

/// <summary>装配选项。文件访问、租约与时钟可由测试替换为内存实现。</summary>
internal sealed record TuiAssemblyOptions
{
    /// <summary>文件访问实现，未给出时使用系统文件访问。</summary>
    public IWorkspaceFiles? Files { get; init; }

    /// <summary>按存档目录建立任务租约的工厂，未给出时使用文件租约。</summary>
    public Func<string, ITaskLeaseStore>? LeaseStores { get; init; }

    /// <summary>打时间戳用的时钟，未给出时使用系统时钟。</summary>
    public TimeProvider? Time { get; init; }
}