using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>执行模块边界：共享层只放契约，核心层只引共享契约，记录保存来源标识。</summary>
public sealed class KernelExecutionTests
{
    [Fact(DisplayName = "执行共享层不引用其他项目")]
    public void ExecutionSharedProjectHasNoProjectReferences()
    {
        string project = Path.Combine(
            KernelRoot,
            "Execution",
            "Contract",
            "Kuroe.Kernel.Execution.Contract.csproj");

        Assert.Empty(ProjectReferences(project));
    }

    [Fact(DisplayName = "执行核只引用执行契约")]
    public void ExecutionCoreReferencesOnlyExecutionContracts()
    {
        string shared = Path.Combine(
            KernelRoot,
            "Execution",
            "Contract",
            "Kuroe.Kernel.Execution.Contract.csproj");
        string core = Path.Combine(
            KernelRoot,
            "Execution",
            "Core",
            "Kuroe.Kernel.Execution.csproj");

        Assert.Equal([shared], ProjectReferences(core));
    }

    [Fact(DisplayName = "执行记录项目只引用执行共享层")]
    public void ExecutionRecordsProjectReferencesOnlyExecutionShared()
    {
        string project = Path.Combine(
            KernelRoot,
            "Execution",
            "Records",
            "Contract",
            "Kuroe.Kernel.Execution.Records.Contract.csproj");

        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.Single(references);
        Assert.Contains(
            Path.Combine(KernelRoot, "Execution", "Contract", "Kuroe.Kernel.Execution.Contract.csproj"),
            references);
    }

    [Fact(DisplayName = "执行记录保存来源标识")]
    public void ExecutionRecordsCaptureTheSourceKey()
    {
        string capture = Path.Combine(
            KernelRoot, "Execution", "Records", "Contract", "ExecutionRecordCapture.cs");

        Assert.Contains("SourceKey", File.ReadAllText(capture), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "执行状态机位于执行核")]
    public void ExecutionStateMachineLivesInCore()
    {
        string shared = Path.Combine(KernelRoot, "Execution", "Contract");
        string core = Path.Combine(KernelRoot, "Execution", "Core");

        Assert.False(File.Exists(Path.Combine(shared, "ExecutionInstance.cs")), $"{Path.Combine(shared, "ExecutionInstance.cs")} 不应存在。");
        Assert.True(File.Exists(Path.Combine(core, "ExecutionInstance.cs")), $"{Path.Combine(core, "ExecutionInstance.cs")} 不存在。");
    }
}
