using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryAssertions;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>MAF 边界：运行期层只依赖契约层与自己的记录定义，文档装配层只引用流程共享契约与流程描述。</summary>
public sealed class MafBoundaryTests
{
    [Fact(DisplayName = "Maf 控制层只引用 Kernel 与 Maf 记录")]
    public void MafControlReferencesOnlyKernelAndMafRecords()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Engine", "Maf",
            "Control",
            "Core",
            "Kuroe.Maf.Control.csproj");
        string control = Path.Combine(KernelRoot, "Control", "Contract");
        string execution = Path.Combine(KernelRoot, "Execution", "Contract");
        string executionRecords = Path.Combine(KernelRoot, "Execution", "Record", "Contract");
        string presentation = Path.Combine(KernelRoot, "Presentation", "Contract");
        string tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");
        string taskRecords = Path.Combine(KernelRoot, "TaskModel", "Record", "Contract");
        string serialization = Path.Combine(KernelRoot, "Serialization", "Contract");
        string mafRecords = Path.Combine(KuroeRoot, "Engine", "Maf", "Record", "Contract");
        string mafDefinition = Path.Combine(KuroeRoot, "Engine", "Maf", "Definition", "Core");

        ReferencesStayUnder(
            project,
            "Kuroe.Maf.Control",
            "契约层、MAF 记录与 MAF 定义",
            control,
            execution,
            executionRecords,
            presentation,
            tasks,
            taskRecords,
            serialization,
            mafRecords,
            mafDefinition);
    }

    [Fact(DisplayName = "Maf 定义层只引用 Kernel 契约")]
    public void MafDefinitionReferencesOnlyKernelContracts()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Engine", "Maf",
            "Definition",
            "Core",
            "Kuroe.Maf.Definition.csproj");
        string execution = Path.Combine(KernelRoot, "Execution", "Contract");
        string tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");

        ReferencesStayUnder(project, "Kuroe.Maf.Definition", "执行共享与任务共享", execution, tasks);
    }

    [Fact(DisplayName = "Maf 运行期项目不含流程区域")]
    public void MafRuntimeProjectsStayFreeOfFlowArea()
    {
        string[] runtime =
        [
            Path.Combine(KuroeRoot, "Engine", "Host", "FlowIntegration", "Maf", "Core"),
            Path.Combine(KuroeRoot, "Engine", "Maf", "Control", "Core"),
            Path.Combine(KuroeRoot, "Engine", "Maf", "Definition", "Core"),
            Path.Combine(KuroeRoot, "Engine", "Maf", "Persistence", "Core"),
            Path.Combine(KuroeRoot, "Engine", "Maf", "Record", "Contract"),
        ];
        string flow = Path.Combine(KuroeRoot, "Engine", "Flow");

        foreach (string directory in runtime)
        {
            IReadOnlyList<string> projects = [.. ProjectFiles(directory)];

            Assert.NotEmpty(projects);
            foreach (string project in projects)
            {
                Assert.DoesNotContain(
                    ProjectReferences(project),
                    reference => IsUnder(reference, flow));
            }
        }
    }

    [Fact(DisplayName = "Maf 文档装配只引用流程描述")]
    public void MafCompilationReferencesOnlyFlowDescription()
    {
        string description = Path.Combine(KuroeRoot, "Engine", "FlowDescription", "Description", "Contract");
        string definition = Path.Combine(KuroeRoot, "Engine", "FlowDescription", "Definition", "Contract");
        string descriptionCompilation = Path.Combine(KuroeRoot, "Engine", "FlowDescription", "Compilation", "Contract");
        string semanticsShared = Path.Combine(KuroeRoot, "Engine", "FlowDescription", "Semantics", "Contract");
        string mafCompilationShared = Path.Combine(KuroeRoot, "Engine", "Maf", "Compilation", "Contract");
        string mafDefinition = Path.Combine(KuroeRoot, "Engine", "Maf", "Definition", "Core");
        string tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");
        string execution = Path.Combine(KernelRoot, "Execution", "Contract");
        string flow = Path.Combine(KuroeRoot, "Engine", "Flow");

        string shared = Path.Combine(
            KuroeRoot,
            "Engine", "Maf",
            "Compilation",
            "Contract",
            "Kuroe.Maf.Compilation.Contract.csproj");
        string compilation = Path.Combine(
            KuroeRoot,
            "Engine", "Maf",
            "Compilation",
            "Core",
            "Kuroe.Maf.Compilation.csproj");

        ReferencesStayUnder(
            shared,
            "Kuroe.Maf.Compilation.Contract",
            "流程描述、MAF 定义与执行契约",
            description,
            definition,
            mafDefinition,
            tasks,
            execution);
        ReferencesStayUnder(
            compilation,
            "Kuroe.Maf.Compilation",
            "流程描述、MAF 定义与 Kernel 契约",
            description,
            definition,
            descriptionCompilation,
            semanticsShared,
            mafCompilationShared,
            mafDefinition,
            tasks,
            execution);
        ReferencesExclude(compilation, "Kuroe.Maf.Compilation", "流程区域", flow);
    }

    [Fact(DisplayName = "流程区域不含 Maf")]
    public void FlowAreaStaysFreeOfMaf()
    {
        string flow = Path.Combine(KuroeRoot, "Engine", "Flow");
        string maf = Path.Combine(KuroeRoot, "Engine", "Maf");

        Assert.NotEmpty(ProjectFiles(flow));
        foreach (string project in ProjectFiles(flow))
        {
            Assert.DoesNotContain(
                ProjectReferences(project),
                reference => IsUnder(reference, maf));
        }
    }

    [Fact(DisplayName = "Maf 流程实现不引用图流程区域")]
    public void MafFlowAreaStaysFreeOfGraphFlowArea()
    {
        string maf = Path.Combine(KuroeRoot, "Engine", "Maf");
        string flow = Path.Combine(KuroeRoot, "Engine", "Flow");

        Assert.NotEmpty(ProjectFiles(maf));
        foreach (string project in ProjectFiles(maf))
        {
            Assert.DoesNotContain(
                ProjectReferences(project),
                reference => IsUnder(reference, flow));
        }
    }

    [Fact(DisplayName = "Maf 装配不引用宿主装配")]
    public void MafAssemblyStaysFreeOfHostAssemblies()
    {
        string[] assembly =
        [
            Path.Combine(KuroeRoot, "Engine", "Host", "FlowIntegration", "Maf", "Core"),
        ];
        string[] host =
        [
            Path.Combine(KuroeRoot, "Engine", "Host", "Composition"),
            Path.Combine(KuroeRoot, "Engine", "Host", "FlowIntegration", "GraphFlow"),
            Path.Combine(KuroeRoot, "Engine", "Host", "Assistant"),
        ];

        foreach (string directory in assembly)
        {
            IReadOnlyList<string> projects = [.. ProjectFiles(directory)];

            Assert.NotEmpty(projects);
            foreach (string project in projects)
            {
                Assert.DoesNotContain(
                    ProjectReferences(project),
                    reference => host.Any(target => IsUnder(reference, target)));
            }
        }
    }
}
