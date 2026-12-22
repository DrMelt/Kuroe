using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryAssertions;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>记录与持久化边界：记录种类的常量与编解码器随实现存放，任务持久化不出现流程模型。</summary>
public sealed class RecordPersistenceTests
{
    [Fact(DisplayName = "图记录项目不含运行期与宿主")]
    public void GraphRecordsProjectStaysFreeOfRuntimeAndHost()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Engine", "Flow",
            "Record",
            "Contract",
            "Kuroe.Flow.Record.Contract.csproj");
        string nodes = Path.Combine(KuroeRoot, "Engine", "Flow", "Graph", "Contract");
        string tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");
        string tasksRecords = Path.Combine(KernelRoot, "TaskModel", "Record", "Contract");
        string execution = Path.Combine(KernelRoot, "Execution", "Contract");
        string description = Path.Combine(KuroeRoot, "Engine", "FlowDescription", "Definition", "Contract");

        ReferencesStayUnder(
            project,
            Path.GetFileName(project),
            "图记录边界",
            nodes,
            tasks,
            tasksRecords,
            execution,
            description);
    }

    [Fact(DisplayName = "持久化项目只引用共享边界")]
    public void PersistenceProjectsReferenceOnlySharedBoundaries()
    {
        string persistence = Path.Combine(KernelRoot, "TaskModel", "Persistence");
        string taskContracts = Path.Combine(KernelRoot, "TaskModel", "Contract");
        string taskPresentation = Path.Combine(KernelRoot, "TaskModel", "Presentation", "Contract");
        string executionContracts = Path.Combine(KernelRoot, "Execution", "Contract");
        string executionRecords = Path.Combine(KernelRoot, "Execution", "Record", "Contract");
        string taskRecords = Path.Combine(KernelRoot, "TaskModel", "Record", "Contract");
        string serialization = Path.Combine(KernelRoot, "Serialization", "Contract");
        string filesShared = Path.Combine(SourceRoot, "FileSystem", "Contract");

        foreach (string project in ProjectFiles(persistence))
        {
            IReadOnlyList<string> references = [.. ProjectReferences(project)
                .Where(reference => IsUnder(reference, SourceRoot))];

            Assert.All(references, reference =>
                Assert.True(
                    IsPersistenceBoundary(reference, persistence)
                        || IsUnder(reference, taskContracts)
                        || IsUnder(reference, taskPresentation)
                        || IsUnder(reference, executionContracts)
                        || IsUnder(reference, executionRecords)
                        || IsUnder(reference, taskRecords)
                        || IsUnder(reference, serialization)
                        || IsUnder(reference, filesShared),
                    $"{Path.GetFileName(project)} 引用了持久化边界之外的 {reference}。"));
        }
    }

    [Fact(DisplayName = "任务持久化项目不含流程模型")]
    public void TaskPersistenceProjectsStayFreeOfFlowModels()
    {
        string persistence = Path.Combine(KernelRoot, "TaskModel", "Persistence");
        string[] projects =
        [
            Path.Combine(persistence, "FileSystem", "Contract", "Kuroe.Kernel.TaskModel.Persistence.FileSystem.Contract.csproj"),
            Path.Combine(persistence, "FileSystem", "Core", "Kuroe.Kernel.TaskModel.Persistence.FileSystem.csproj"),
            Path.Combine(persistence, "Restoring", "Contract", "Kuroe.Kernel.TaskModel.Persistence.Restoring.Contract.csproj"),
            Path.Combine(persistence, "Restoring", "Core", "Kuroe.Kernel.TaskModel.Persistence.Restoring.csproj"),
            Path.Combine(persistence, "Saving", "Contract", "Kuroe.Kernel.TaskModel.Persistence.Saving.Contract.csproj"),
            Path.Combine(persistence, "Saving", "Core", "Kuroe.Kernel.TaskModel.Persistence.Saving.csproj"),
            Path.Combine(
                persistence,
                "Serialization",
                "Contract",
                "Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract.csproj"),
            Path.Combine(
                persistence,
                "Serialization",
                "Json",
                "Core",
                "Kuroe.Kernel.TaskModel.Persistence.Serialization.Json.csproj"),
        ];
        string graphRecords = Path.Combine(KuroeRoot, "Engine", "Flow", "Record", "Contract");
        string nodeContracts = Path.Combine(KuroeRoot, "Engine", "Flow", "Graph", "Contract");

        foreach (string project in projects)
        {
            ReferencesExclude(
                project,
                Path.GetFileName(project),
                "图或节点模型",
                graphRecords,
                nodeContracts);
        }
    }

    [Fact(DisplayName = "流程记录编解码器位于集中序列化之外")]
    public void FlowRecordCodecsLiveOutsideCentralSerialization()
    {
        string persistence = Path.Combine(KernelRoot, "TaskModel", "Persistence", "Serialization");
        string graphCodec = Path.Combine(KuroeRoot, "Engine", "Flow", "Persistence", "Serialization", "Graph", "Core");
        string code = Path.Combine(KuroeRoot, "Engine", "CodeFlow", "Persistence", "Core");

        Assert.True(File.Exists(Path.Combine(graphCodec, "GraphFlowRecordCodec.cs")), $"{Path.Combine(graphCodec, "GraphFlowRecordCodec.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(code, "CodeFlowRecordCodec.cs")), $"{Path.Combine(code, "CodeFlowRecordCodec.cs")} 不存在。");
        Assert.False(File.Exists(Path.Combine(persistence, "Contract", "FlowRecordCodec.cs")), $"{Path.Combine(persistence, "Contract", "FlowRecordCodec.cs")} 不应存在。");
    }

    [Fact(DisplayName = "流程记录种类常量随实现存放")]
    public void FlowRecordKindConstantsLiveWithImplementations()
    {
        string graph = Path.Combine(
            KuroeRoot,
            "Engine", "Flow",
            "Record",
            "Contract",
            "GraphFlowKind.cs");
        string code = Path.Combine(
            KuroeRoot,
            "Engine", "CodeFlow",
            "Record",
            "Contract",
            "CodeFlowKind.cs");
        Assert.True(File.Exists(graph), $"{graph} 不存在。");
        Assert.True(File.Exists(code), $"{code} 不存在。");
    }

    [Fact(DisplayName = "Maf 记录种类随其实现存放")]
    public void MafRecordKindLivesWithItsImplementation()
    {
        string kind = Path.Combine(
            KuroeRoot,
            "Engine", "Maf",
            "Record",
            "Contract",
            "MafFlowKind.cs");
        Assert.True(File.Exists(kind), $"{kind} 不存在。");
    }

    [Fact(DisplayName = "流程记录编解码端口位于 Kernel")]
    public void FlowRecordCodecPortLivesInKernel()
    {
        string port = Path.Combine(KernelRoot, "TaskModel", "Record", "Contract", "FlowRecordCodec.cs");

        Assert.True(File.Exists(port), $"{port} 不存在。");
        Assert.Contains("interface IFlowRecordCodec", File.ReadAllText(port), StringComparison.Ordinal);
    }

    private static bool IsPersistenceBoundary(string project, string persistence)
    {
        string directory = DirectoryOf(project);

        return IsUnder(directory, persistence)
            && string.Equals(Path.GetFileName(directory), "Contract", StringComparison.Ordinal);
    }
}
