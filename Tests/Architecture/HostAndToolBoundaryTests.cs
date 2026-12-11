using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>宿主与工具边界：除交互终端外宿主不引用图运行期与图共享层；交互终端注册图节点能力，只额外引用图共享层与图契约层。
/// 工具共享项不依赖同模块核心与文件访问。</summary>
public sealed class HostAndToolBoundaryTests
{
    [Fact(DisplayName = "文件访问共享层不含核心实现与文件 IO")]
    public void FileAccess_shared_project_stays_free_of_core_and_file_io()
    {
        string fileAccess = Path.Combine(AbilityRoot, "Tool", "FileAccess");
        string shared = Path.Combine(fileAccess, "Shared", "Kuroe.Host.Ability.Tool.FileAccess.Shared.csproj");
        string core = Path.Combine(fileAccess, "Core", "Kuroe.Host.Ability.Tool.FileAccess.csproj");
        IReadOnlyList<string> sharedReferences = ProjectReferences(shared);

        Assert.DoesNotContain(sharedReferences, reference => IsUnder(reference, Path.Combine(fileAccess, "Core")));
        Assert.DoesNotContain(sharedReferences, reference =>
            IsUnder(reference, Path.Combine(SourceRoot, "Files")));
        Assert.Contains(shared, ProjectReferences(core));
    }

    [Fact(DisplayName = "工具共享项只引用工具契约共享层")]
    public void Tool_shared_projects_stay_within_contract()
    {
        string tool = Path.Combine(AbilityRoot, "Tool");
        string contractShared = Path.Combine(
            tool,
            "Contract",
            "Shared",
            "Kuroe.Host.Ability.Tool.Contract.Shared.csproj");
        string contractCore = Path.Combine(
            tool,
            "Contract",
            "Core",
            "Kuroe.Host.Ability.Tool.Contract.csproj");
        string implementation = Path.Combine(tool, "Implementation");
        string fileAccessCore = Path.Combine(tool, "FileAccess", "Core");
        List<string> projects =
        [
            .. Directory
                .EnumerateDirectories(tool, "Shared", SearchOption.AllDirectories)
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
    public void Tool_contract_projects_stay_free_of_platform_paths()
    {
        string tool = Path.Combine(AbilityRoot, "Tool");
        string platform = Path.Combine(KuroeRoot, "Host", "Platform");
        string[] projects =
        [
            Path.Combine(tool, "Contract", "Core", "Kuroe.Host.Ability.Tool.Contract.csproj"),
            Path.Combine(tool, "Contract", "Shared", "Kuroe.Host.Ability.Tool.Contract.Shared.csproj"),
        ];

        Assert.All(projects, project =>
        {
            IReadOnlyList<string> references = ProjectReferences(project);

            Assert.DoesNotContain(references, reference => IsUnder(reference, platform));
        });
    }

    [Fact(DisplayName = "宿主开始输入项目只引用中性契约")]
    public void Host_start_inputs_reference_only_neutral_contracts()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "HostInputs",
            "Core",
            "Kuroe.Host.FlowIntegration.HostInputs.csproj");
        string host = Path.Combine(KuroeRoot, "Host");
        string platform = Path.Combine(host, "Platform");
        string runnerShared = Path.Combine(AbilityRoot, "Runner", "Shared");
        string files = Path.Combine(SourceRoot, "Files");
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
    public void Flow_examples_reference_only_host_assembly_and_neutral_contracts()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "Examples",
            "Core",
            "Kuroe.Host.FlowIntegration.Examples.csproj");
        string host = Path.Combine(KuroeRoot, "Host");
        string composition = Path.Combine(host, "Composition");
        string hostInputs = Path.Combine(host, "FlowIntegration", "HostInputs");
        string flowLibrary = Path.Combine(KuroeRoot, "Flow", "Library");
        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.NotEmpty(references);
        Assert.All(
            references,
            reference => Assert.True(
                IsUnder(reference, composition)
                    || IsUnder(reference, hostInputs)
                    || IsUnder(reference, flowLibrary)
                    || IsUnder(reference, Path.Combine(SourceRoot, "Files"))
                    || IsUnder(reference, KernelRoot),
                $"{project} 引用了 {reference}。"));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(host, "FlowIntegration", "GraphFlow")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(host, "FlowIntegration", "Maf")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(host, "FlowIntegration", "Flows")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Flow", "Control")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Flow", "Graph")));
    }

    [Fact(DisplayName = "除交互终端外宿主不引用图运行期与图共享层")]
    public void Hosts_do_not_reference_graph_runtime_or_node_shared()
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
                IsUnder(reference, Path.Combine(KuroeRoot, "Flow", "Graph", "Shared")));
        }
    }

    [Fact(DisplayName = "交互终端只额外引用图共享层与图契约层")]
    public void Interactive_terminals_reference_only_graph_shared_and_graph_contracts_from_flow()
    {
        string[] projects =
        [
            Path.Combine(KuroeRoot, "Console", "Kuroe.Console.csproj"),
        ];
        string flow = Path.Combine(KuroeRoot, "Flow");
        string graphShared = Path.Combine(flow, "Graph", "Shared", "Kuroe.Flow.Graph.Shared.csproj");
        string control = Path.Combine(flow, "Control", "Core", "Kuroe.Flow.Control.csproj");
        string records = Path.Combine(flow, "Records", "Shared", "Kuroe.Flow.Records.Shared.csproj");
        string library = Path.Combine(flow, "Library", "Core", "Kuroe.Flow.Library.csproj");
        string graphFlow = Path.Combine(KuroeRoot, "Host", "FlowIntegration", "GraphFlow", "Core", "Kuroe.Host.FlowIntegration.GraphFlow.csproj");

        foreach (string project in projects)
        {
            string name = Path.GetFileNameWithoutExtension(project);
            IReadOnlyList<string> references = ProjectReferences(project);

            Assert.Contains(graphShared, references);
            Assert.Contains(graphFlow, references);
            Assert.All(
                references.Where(reference => IsUnder(reference, flow)),
                reference => Assert.True(
                    string.Equals(reference, graphShared, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(reference, control, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(reference, records, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(reference, library, StringComparison.OrdinalIgnoreCase),
                    $"{name} 引用了图区域的 {reference}。"));
        }
    }

    [Fact(DisplayName = "工具配置层不含文件访问与具体格式")]
    public void Tool_config_layer_stays_free_of_file_access_and_formats()
    {
        string project = Path.Combine(AbilityRoot, "Tool", "Json", "Kuroe.Host.Ability.Tool.Json.csproj");
        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.NotEmpty(references);
        Assert.DoesNotContain(references, reference => IsUnder(reference, Path.Combine(SourceRoot, "Files")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(AbilityRoot, "Tool", "Implementation")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(AbilityRoot, "Tool", "FileAccess")));
    }
}
