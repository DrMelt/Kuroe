using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryAssertions;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>宿主与工具边界：除交互终端外宿主不引用图运行期与图共享层；交互终端注册图节点能力，只额外引用图契约层。
/// 工具共享项不依赖同模块核心与文件访问。</summary>
public sealed class HostAndToolBoundaryTests
{
    [Fact(DisplayName = "文件访问共享层不含核心实现与文件 IO")]
    public void FileAccessSharedProjectStaysFreeOfCoreAndFileIo()
    {
        string fileAccess = Path.Combine(AbilityRoot, "Tool", "FileAccess");
        string shared = Path.Combine(fileAccess, "Contract", "Kuroe.Host.Ability.Tool.FileAccess.Contract.csproj");
        string core = Path.Combine(fileAccess, "Core", "Kuroe.Host.Ability.Tool.FileAccess.csproj");
        IReadOnlyList<string> sharedReferences = ProjectReferences(shared);

        Assert.DoesNotContain(sharedReferences, reference => IsUnder(reference, Path.Combine(fileAccess, "Core")));
        Assert.DoesNotContain(sharedReferences, reference =>
            IsUnder(reference, Path.Combine(SourceRoot, "FileSystem")));
        Assert.Contains(shared, ProjectReferences(core));
    }

    [Fact(DisplayName = "工具共享项只引用工具契约共享层")]
    public void ToolSharedProjectsStayWithinContract()
    {
        string tool = Path.Combine(AbilityRoot, "Tool");
        string contractShared = Path.Combine(
            tool,
            "Surface",
            "Contract",
            "Kuroe.Host.Ability.Tool.Surface.Contract.csproj");
        string contractCore = Path.Combine(
            tool,
            "Surface",
            "Core",
            "Kuroe.Host.Ability.Tool.Surface.csproj");
        string implementation = Path.Combine(tool, "Implementation");
        string fileAccessCore = Path.Combine(tool, "FileAccess", "Core");
        List<string> projects =
        [
            .. Directory
                .EnumerateDirectories(tool, "Contract", SearchOption.AllDirectories)
                .Where(directory => !IsBuildOutput(directory))
                .SelectMany(directory => Directory.EnumerateFiles(directory, "*.csproj"))
                .Where(project => !string.Equals(project, contractShared, StringComparison.OrdinalIgnoreCase)),
        ];

        Assert.NotEmpty(projects);
        Assert.All(projects, project =>
        {
            IReadOnlyList<string> references = ProjectReferences(project);

            Assert.DoesNotContain(
                references,
                reference => string.Equals(reference, contractCore, StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(references, reference => IsUnder(reference, implementation));
            Assert.DoesNotContain(references, reference => IsUnder(reference, fileAccessCore));
            Assert.Contains(
                references,
                reference => string.Equals(reference, contractShared, StringComparison.OrdinalIgnoreCase));
        });
    }

    [Fact(DisplayName = "工具契约项目不含文件路径职责")]
    public void ToolContractProjectsStayFreeOfPlatformPaths()
    {
        string tool = Path.Combine(AbilityRoot, "Tool");
        string platform = Path.Combine(KuroeRoot, "Host", "Platform");
        string[] projects =
        [
            Path.Combine(tool, "Surface", "Core", "Kuroe.Host.Ability.Tool.Surface.csproj"),
            Path.Combine(tool, "Surface", "Contract", "Kuroe.Host.Ability.Tool.Surface.Contract.csproj"),
        ];

        Assert.All(projects, project =>
        {
            IReadOnlyList<string> references = ProjectReferences(project);

            Assert.DoesNotContain(references, reference => IsUnder(reference, platform));
        });
    }

    [Fact(DisplayName = "宿主开始输入项目只引用中性契约")]
    public void HostStartInputsReferenceOnlyNeutralContracts()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "HostInput",
            "Core",
            "Kuroe.Host.FlowIntegration.HostInput.csproj");
        string host = Path.Combine(KuroeRoot, "Host");
        string platform = Path.Combine(host, "Platform");
        string runnerShared = Path.Combine(AbilityRoot, "Runner", "Contract");
        string files = Path.Combine(SourceRoot, "FileSystem");
        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.NotEmpty(references);
        Assert.All(
            references,
            reference => Assert.True(
                IsUnder(reference, platform)
                    || IsUnder(reference, runnerShared)
                    || IsUnder(reference, files)
                    || IsUnder(reference, KernelRoot),
                $"{project} 引用了 {reference}。"));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(host, "Composition")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(host, "FlowIntegration", "GraphFlow")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(host, "FlowIntegration", "Maf")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Flow")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Maf")));
    }

    [Fact(DisplayName = "内置示例项目只引用宿主装配与中性契约")]
    public void FlowExamplesReferenceOnlyHostAssemblyAndNeutralContracts()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "Example",
            "Core",
            "Kuroe.Host.FlowIntegration.Example.csproj");
        string host = Path.Combine(KuroeRoot, "Host");
        string composition = Path.Combine(host, "Composition");
        string hostInputs = Path.Combine(host, "FlowIntegration", "HostInput");
        string flowLibrary = Path.Combine(KuroeRoot, "Host", "FlowIntegration", "Library");
        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.NotEmpty(references);
        Assert.All(
            references,
            reference => Assert.True(
                IsUnder(reference, composition)
                    || IsUnder(reference, hostInputs)
                    || IsUnder(reference, flowLibrary)
                    || IsUnder(reference, Path.Combine(SourceRoot, "FileSystem"))
                    || IsUnder(reference, KernelRoot),
                $"{project} 引用了 {reference}。"));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(host, "FlowIntegration", "GraphFlow")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(host, "FlowIntegration", "Maf")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(host, "FlowIntegration", "Flow")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Flow", "Control")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Flow", "Graph")));
    }

    [Fact(DisplayName = "除交互终端外宿主不引用图运行期与图共享层")]
    public void HostsDoNotReferenceGraphRuntimeOrNodeShared()
    {
        string[] projects =
        [
            Path.Combine(KuroeRoot, "Cli", "Kuroe.Cli.csproj"),
            Path.Combine(KuroeRoot, "Host", "Assistant", "Core", "Kuroe.Host.Assistant.csproj"),
            Path.Combine(
                AbilityRoot,
                "Tool",
                "Implementation",
                "KuroeInfo",
                "Core",
                "Kuroe.Host.Ability.Tool.Implementation.KuroeInfo.csproj"),
        ];

        foreach (string project in projects)
        {
            IReadOnlyList<string> references = ProjectReferences(project);

            Assert.DoesNotContain(references, reference =>
                IsUnder(reference, Path.Combine(KuroeRoot, "Flow", "Control", "Core")));
            Assert.DoesNotContain(references, reference =>
                IsUnder(reference, Path.Combine(KuroeRoot, "Flow", "Graph", "Contract")));
        }
    }

    [Fact(DisplayName = "交互终端只额外引用图契约层")]
    public void InteractiveTerminalReferencesOnlyGraphContract()
    {
        string project = Path.Combine(KuroeRoot, "Console", "Kuroe.Console.csproj");
        string flow = Path.Combine(KuroeRoot, "Flow");
        string graphContract = Path.Combine(flow, "Graph", "Contract", "Kuroe.Flow.Graph.Contract.csproj");
        string graphFlow = Path.Combine(KuroeRoot, "Host", "FlowIntegration", "GraphFlow", "Core", "Kuroe.Host.FlowIntegration.GraphFlow.csproj");
        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.Contains(graphContract, references);
        Assert.Contains(graphFlow, references);
        Assert.All(
            references.Where(reference => IsUnder(reference, flow)),
            reference => Assert.True(
                string.Equals(reference, graphContract, StringComparison.OrdinalIgnoreCase),
                $"{Path.GetFileNameWithoutExtension(project)} 引用了图区域的 {reference}。"));
    }

    [Fact(DisplayName = "命令行入口不引用流程实现与描述契约")]
    public void CommandLineEntryStaysOutOfFlowImplementationsAndDescription()
    {
        string project = Path.Combine(KuroeRoot, "Cli", "Kuroe.Cli.csproj");
        string flow = Path.Combine(KuroeRoot, "Flow");
        string maf = Path.Combine(KuroeRoot, "Maf");
        string description = Path.Combine(KuroeRoot, "FlowDescription");
        string mafAssembly = Path.Combine(KuroeRoot, "Host", "FlowIntegration", "Maf");
        string controlRuntime = Path.Combine(KernelRoot, "Control", "Runtime");
        string nodes = Path.Combine(AbilityRoot, "Node");
        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.NotEmpty(references);
        Assert.DoesNotContain(references, reference => IsUnder(reference, maf));
        Assert.DoesNotContain(references, reference => IsUnder(reference, description));
        Assert.DoesNotContain(references, reference => IsUnder(reference, mafAssembly));
        Assert.DoesNotContain(references, reference => IsUnder(reference, controlRuntime));
        Assert.DoesNotContain(references, reference => IsUnder(reference, nodes));
        Assert.DoesNotContain(references, reference => IsUnder(reference, flow));
    }

    [Fact(DisplayName = "共享流程库只引用描述、任务与存储契约")]
    public void SharedFlowLibraryStaysFreeOfImplementations()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "Library",
            "Core",
            "Kuroe.Host.FlowIntegration.Library.csproj");
        string contract = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "Library",
            "FileSystem",
            "Contract",
            "Kuroe.Host.FlowIntegration.Library.FileSystem.Contract.csproj");
        string storageContract = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "Library",
            "FileSystem",
            "Contract");
        string description = Path.Combine(KuroeRoot, "FlowDescription");
        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.Contains(contract, references);
        ReferencesStayUnder(
            project,
            "共享流程库",
            "描述、任务与存储契约",
            Path.Combine(SourceRoot, "FileSystem", "Contract"),
            storageContract,
            Path.Combine(description, "Description", "Contract"),
            Path.Combine(description, "Definition", "Contract"),
            Path.Combine(description, "Compilation", "Contract"),
            Path.Combine(description, "Semantics", "Contract"),
            Path.Combine(KernelRoot, "TaskModel", "Contract"));
    }

    [Fact(DisplayName = "共享流程库文件系统层只实现契约")]
    public void SharedFlowLibraryFileSystemImplementsTheContract()
    {
        string contract = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "Library",
            "FileSystem",
            "Contract",
            "Kuroe.Host.FlowIntegration.Library.FileSystem.Contract.csproj");
        string storage = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "Library",
            "FileSystem",
            "Core",
            "Kuroe.Host.FlowIntegration.Library.FileSystem.csproj");
        string library = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "Library",
            "Core",
            "Kuroe.Host.FlowIntegration.Library.csproj");
        string description = Path.Combine(
            KuroeRoot,
            "FlowDescription",
            "Description",
            "Contract",
            "Kuroe.FlowDescription.Description.Contract.csproj");
        IReadOnlyList<string> storageReferences = ProjectReferences(storage);

        Assert.Contains(contract, storageReferences);
        Assert.DoesNotContain(storageReferences, reference => IsUnder(reference, library));
        Assert.All(
            ProjectReferences(contract),
            reference => Assert.True(
                string.Equals(reference, description, StringComparison.OrdinalIgnoreCase),
                $"流程库文件系统契约引用了 {reference}。"));
    }

    [Fact(DisplayName = "工具配置层不含文件访问与具体格式")]
    public void ToolConfigLayerStaysFreeOfFileAccessAndFormats()
    {
        string project = Path.Combine(AbilityRoot, "Tool", "Json", "Kuroe.Host.Ability.Tool.Json.csproj");
        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.NotEmpty(references);
        Assert.DoesNotContain(references, reference => IsUnder(reference, Path.Combine(SourceRoot, "FileSystem")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(AbilityRoot, "Tool", "Implementation")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(AbilityRoot, "Tool", "FileAccess")));
    }
}
