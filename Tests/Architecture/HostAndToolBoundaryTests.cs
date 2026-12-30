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
        string platform = Path.Combine(KuroeRoot, "Engine", "Host", "Platform");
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
            "Engine", "Host",
            "FlowIntegration",
            "HostInput",
            "Core",
            "Kuroe.Host.FlowIntegration.HostInput.csproj");
        string host = Path.Combine(KuroeRoot, "Engine", "Host");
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
            IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Flow")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Maf")));
    }

    [Fact(DisplayName = "内置示例项目只引用宿主装配与中性契约")]
    public void FlowExamplesReferenceOnlyHostAssemblyAndNeutralContracts()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Engine", "Host",
            "FlowIntegration",
            "Example",
            "Core",
            "Kuroe.Host.FlowIntegration.Example.csproj");
        string host = Path.Combine(KuroeRoot, "Engine", "Host");
        string composition = Path.Combine(host, "Composition");
        string hostInputs = Path.Combine(host, "FlowIntegration", "HostInput");
        string flowLibrary = Path.Combine(KuroeRoot, "Engine", "Host", "FlowIntegration", "Library");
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
            IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Flow", "Control")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Flow", "Graph")));
    }

    [Fact(DisplayName = "除交互终端外宿主不引用图运行期与图共享层")]
    public void HostsDoNotReferenceGraphRuntimeOrNodeShared()
    {
        string[] projects =
        [
            Path.Combine(KuroeRoot, "Entry", "Cli", "Kuroe.Cli.csproj"),
            Path.Combine(KuroeRoot, "Engine", "Host", "Assistant", "Core", "Kuroe.Host.Assistant.csproj"),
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
                IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Flow", "Control", "Core")));
            Assert.DoesNotContain(references, reference =>
                IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Flow", "Graph", "Contract")));
        }
    }

    [Fact(DisplayName = "交互终端只引用代码接口与展示层")]
    public void InteractiveTerminalReferencesOnlyTheApplicationAndPresentationLayers()
    {
        string project = Path.Combine(KuroeRoot, "Entry", "Console", "Kuroe.Console.csproj");
        string application = Path.Combine(KuroeRoot, "Application");
        string presentation = Path.Combine(KuroeRoot, "Presentation");
        string transport = Path.Combine(KuroeRoot, "Transport");
        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.NotEmpty(references);
        Assert.All(references, reference => Assert.True(
            IsUnder(reference, application) || IsUnder(reference, presentation) || IsUnder(reference, transport),
            $"{Path.GetFileNameWithoutExtension(project)} 引用了核心区域的 {reference}。"));
        Assert.Contains(
            Path.Combine(application, "Contract", "Kuroe.Application.Contract.csproj"),
            references);
        Assert.Contains(
            Path.Combine(presentation, "Core", "Kuroe.Presentation.csproj"),
            references);
    }

    [Fact(DisplayName = "代码接口契约只引用共享模型")]
    public void ApplicationContractHasNoProjectReferences()
    {
        string project = Path.Combine(KuroeRoot, "Application", "Contract", "Kuroe.Application.Contract.csproj");
        string model = Path.Combine(KuroeRoot, "Application", "Model", "Kuroe.Application.Model.csproj");

        IReadOnlyList<string> references = ProjectReferences(project);
        Assert.Equal([model], references);
    }

    [Fact(DisplayName = "客户端契约只引用共享模型")]
    public void ClientContractReferencesOnlyTheSharedModel()
    {
        string project = Path.Combine(KuroeRoot, "Transport", "Client", "Contract", "Kuroe.Transport.Client.Contract.csproj");
        string model = Path.Combine(KuroeRoot, "Application", "Model", "Kuroe.Application.Model.csproj");

        Assert.Equal([model], ProjectReferences(project));
    }

    [Fact(DisplayName = "客户端本地实现只引用客户端契约与代码接口")]
    public void ClientLocalReferencesOnlyClientContractAndApplication()
    {
        string project = Path.Combine(KuroeRoot, "Transport", "Client", "Local", "Kuroe.Transport.Client.Local.csproj");
        string clientContract = Path.Combine(KuroeRoot, "Transport", "Client", "Contract");
        string applicationContract = Path.Combine(KuroeRoot, "Application", "Contract");
        string applicationModel = Path.Combine(KuroeRoot, "Application", "Model");

        ReferencesStayUnder(
            project,
            "Kuroe.Transport.Client.Local",
            "客户端契约与代码接口契约和共享模型",
            clientContract,
            applicationContract,
            applicationModel);
    }

    [Fact(DisplayName = "传输客户端适配只引用客户端契约、共享模型、传输契约与协议")]
    public void TransportClientReferencesOnlyClientContractModelAndTransport()
    {
        string client = Path.Combine(KuroeRoot, "Transport", "Http", "Client", "Kuroe.Transport.Http.Client.csproj");
        string clientContract = Path.Combine(KuroeRoot, "Transport", "Client", "Contract");
        string model = Path.Combine(KuroeRoot, "Application", "Model");
        string transportContract = Path.Combine(KuroeRoot, "Transport", "Contract");
        string protocol = Path.Combine(KuroeRoot, "Transport", "Http", "Protocol");
        IReadOnlyList<string> references = ProjectReferences(client);

        Assert.NotEmpty(references);
        Assert.All(references, reference =>
            Assert.True(
                IsUnder(reference, clientContract)
                    || IsUnder(reference, model)
                    || IsUnder(reference, transportContract)
                    || IsUnder(reference, protocol),
                $"{client} 引用了 {reference}。"));
        Assert.DoesNotContain(
            references,
            reference => IsUnder(reference, Path.Combine(KuroeRoot, "Transport", "Http", "Server")));
        Assert.DoesNotContain(
            references,
            reference => IsUnder(reference, Path.Combine(KuroeRoot, "Transport", "Client", "Local")));
    }

    [Fact(DisplayName = "传输服务端适配只引用代码接口与协议")]
    public void TransportServerReferencesOnlyTheCodeInterfaceAndProtocol()
    {
        string server = Path.Combine(KuroeRoot, "Transport", "Http", "Server", "Kuroe.Transport.Http.Server.csproj");
        string application = Path.Combine(KuroeRoot, "Application");
        string protocol = Path.Combine(KuroeRoot, "Transport", "Http", "Protocol");
        string applicationCore = Path.Combine(KuroeRoot, "Application", "Core");

        Assert.NotEmpty(ProjectReferences(server));
        Assert.All(ProjectReferences(server), reference =>
            Assert.True(
                IsUnder(reference, application) || IsUnder(reference, protocol),
                $"{server} 引用了 {reference}。"));
        Assert.DoesNotContain(
            ProjectReferences(server),
            reference => IsUnder(reference, applicationCore));
    }

    [Fact(DisplayName = "服务端入口只引用代码接口与传输服务端适配")]
    public void ServerEntryReferencesOnlyTheCodeInterfaceAndTransportServer()
    {
        string server = Path.Combine(KuroeRoot, "Entry", "Server", "Kuroe.Server.csproj");
        string application = Path.Combine(KuroeRoot, "Application");
        string transportServer = Path.Combine(KuroeRoot, "Transport", "Http", "Server");

        Assert.NotEmpty(ProjectReferences(server));
        Assert.All(ProjectReferences(server), reference =>
            Assert.True(
                IsUnder(reference, application) || IsUnder(reference, transportServer),
                $"{server} 引用了 {reference}。"));
    }

    [Fact(DisplayName = "事件入口只引用代码接口与传输客户端层")]
    public void EventGatewayEntryReferencesOnlyTheCodeInterfaceAndTransportClient()
    {
        string gateway = Path.Combine(KuroeRoot, "Entry", "EventGateway", "Kuroe.EventGateway.csproj");
        string application = Path.Combine(KuroeRoot, "Application");
        string transport = Path.Combine(KuroeRoot, "Transport");
        IReadOnlyList<string> references = ProjectReferences(gateway);

        Assert.NotEmpty(references);
        Assert.All(references, reference =>
            Assert.True(
                IsUnder(reference, application) || IsUnder(reference, transport),
                $"{gateway} 引用了 {reference}。"));
        Assert.Contains(
            Path.Combine(application, "Core", "Kuroe.Application.csproj"),
            references);
        Assert.Contains(
            Path.Combine(transport, "Client", "Local", "Kuroe.Transport.Client.Local.csproj"),
            references);
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(transport, "Http", "Server")));
    }

    [Fact(DisplayName = "展示契约与展示层只引用代码接口与契约层")]
    public void PresentationProjectsReferenceOnlyTheCodeInterface()
    {
        string contract = Path.Combine(KuroeRoot, "Presentation", "Contract", "Kuroe.Presentation.Contract.csproj");
        string core = Path.Combine(KuroeRoot, "Presentation", "Core", "Kuroe.Presentation.csproj");
        string clientContract = Path.Combine(KuroeRoot, "Transport", "Client", "Contract");
        string model = Path.Combine(KuroeRoot, "Application", "Model");

        Assert.All(ProjectReferences(contract), reference =>
            Assert.True(IsUnder(reference, model), $"{contract} 引用了 {reference}。"));
        Assert.All(ProjectReferences(core), reference =>
            Assert.True(
                IsUnder(reference, clientContract) || IsUnder(reference, model) || IsUnder(reference, Path.Combine(KuroeRoot, "Presentation", "Contract")),
                $"{core} 引用了 {reference}。"));
    }

    [Fact(DisplayName = "命令行入口不引用流程实现与描述契约")]
    public void CommandLineEntryStaysOutOfFlowImplementationsAndDescription()
    {
        string project = Path.Combine(KuroeRoot, "Entry", "Cli", "Kuroe.Cli.csproj");
        string flow = Path.Combine(KuroeRoot, "Engine", "Flow");
        string maf = Path.Combine(KuroeRoot, "Engine", "Maf");
        string description = Path.Combine(KuroeRoot, "Engine", "FlowDescription");
        string mafAssembly = Path.Combine(KuroeRoot, "Engine", "Host", "FlowIntegration", "Maf");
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
            "Engine", "Host",
            "FlowIntegration",
            "Library",
            "Core",
            "Kuroe.Host.FlowIntegration.Library.csproj");
        string contract = Path.Combine(
            KuroeRoot,
            "Engine", "Host",
            "FlowIntegration",
            "Library",
            "FileSystem",
            "Contract",
            "Kuroe.Host.FlowIntegration.Library.FileSystem.Contract.csproj");
        string storageContract = Path.Combine(
            KuroeRoot,
            "Engine", "Host",
            "FlowIntegration",
            "Library",
            "FileSystem",
            "Contract");
        string description = Path.Combine(KuroeRoot, "Engine", "FlowDescription");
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
            "Engine", "Host",
            "FlowIntegration",
            "Library",
            "FileSystem",
            "Contract",
            "Kuroe.Host.FlowIntegration.Library.FileSystem.Contract.csproj");
        string storage = Path.Combine(
            KuroeRoot,
            "Engine", "Host",
            "FlowIntegration",
            "Library",
            "FileSystem",
            "Core",
            "Kuroe.Host.FlowIntegration.Library.FileSystem.csproj");
        string library = Path.Combine(
            KuroeRoot,
            "Engine", "Host",
            "FlowIntegration",
            "Library",
            "Core",
            "Kuroe.Host.FlowIntegration.Library.csproj");
        string description = Path.Combine(
            KuroeRoot,
            "Engine", "FlowDescription",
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
