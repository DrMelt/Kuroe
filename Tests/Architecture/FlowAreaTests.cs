using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryAssertions;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>流程区域边界：共享层是纯模型，节点与图各自持有实现，流程区域与代码流程互不引用。</summary>
public sealed class FlowAreaTests
{
    [Fact(DisplayName = "图流程装配不引用执行核")]
    public void GraphFlowDoesNotReferenceExecutionCore()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "GraphFlow",
            "Core",
            "Kuroe.Host.FlowIntegration.GraphFlow.csproj");
        string execution = Path.Combine(KernelRoot, "Execution", "Core");

        Assert.DoesNotContain(
            ProjectReferences(project),
            reference => IsUnder(reference, execution));
    }

    [Fact(DisplayName = "节点项目不引用流程实现")]
    public void NodeProjectsDoNotReferenceFlowImplementation()
    {
        string nodes = Path.Combine(AbilityRoot, "Node");
        string execution = Path.Combine(KernelRoot, "Execution", "Core");
        string flow = Path.Combine(KuroeRoot, "Kernel", "TaskModel", "Runtime");
        string graphRecords = Path.Combine(KuroeRoot, "Flow", "Record");

        Assert.NotEmpty(ProjectFiles(nodes));
        foreach (string project in ProjectFiles(nodes))
        {
            IReadOnlyList<string> references = ProjectReferences(project);

            Assert.DoesNotContain(references, reference => IsUnder(reference, execution));
            Assert.DoesNotContain(references, reference => IsUnder(reference, flow));
            Assert.DoesNotContain(references, reference => IsUnder(reference, graphRecords));
        }
    }

    [Fact(DisplayName = "图流程装配引用图共享层")]
    public void GraphFlowReferencesGraphShared()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "GraphFlow",
            "Core",
            "Kuroe.Host.FlowIntegration.GraphFlow.csproj");
        string graphShared = Path.Combine(
            KuroeRoot,
            "Flow",
            "Graph",
            "Contract",
            "Kuroe.Flow.Graph.Contract.csproj");

        Assert.Contains(graphShared, ProjectReferences(project));
    }

    [Fact(DisplayName = "图共享层只引用描述与契约层")]
    public void GraphSharedProjectReferencesOnlyContractLayers()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Flow",
            "Graph",
            "Contract",
            "Kuroe.Flow.Graph.Contract.csproj");
        string tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");
        string execution = Path.Combine(KernelRoot, "Execution", "Contract");
        string description = Path.Combine(KuroeRoot, "FlowDescription", "Definition", "Contract");

        ReferencesStayUnder(project, "Kuroe.Flow.Graph.Contract", "描述、契约层与执行共享层", tasks, execution, description);
    }

    [Fact(DisplayName = "图编译引用语义层与描述契约")]
    public void FlowCompilationReferencesDescriptionSemantics()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Flow",
            "Compilation",
            "Core",
            "Kuroe.Flow.Compilation.csproj");
        string description = Path.Combine(KuroeRoot, "FlowDescription", "Description", "Contract");
        string definition = Path.Combine(KuroeRoot, "FlowDescription", "Definition", "Contract");
        string compilation = Path.Combine(KuroeRoot, "FlowDescription", "Compilation", "Core");
        string semantics = Path.Combine(KuroeRoot, "FlowDescription", "Semantics", "Contract");
        string graph = Path.Combine(KuroeRoot, "Flow", "Graph", "Contract");
        string tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");

        ReferencesStayUnder(
            project,
            "Kuroe.Flow.Compilation",
            "图共享、描述契约与语义共享层",
            graph,
            description,
            definition,
            compilation,
            semantics,
            tasks);
    }

    [Fact(DisplayName = "流程项目不引用宿主目录")]
    public void FlowProjectsDoNotReferenceHostRoot()
    {
        string[] areas =
        [
            Path.Combine(KuroeRoot, "Flow"),
            Path.Combine(KuroeRoot, "Maf"),
        ];
        string host = Path.Combine(KuroeRoot, "Host");

        foreach (string area in areas)
        {
            Assert.NotEmpty(ProjectFiles(area));
            foreach (string project in ProjectFiles(area))
            {
                Assert.DoesNotContain(
                    ProjectReferences(project),
                    reference => IsUnder(reference, host));
            }
        }
    }

    [Fact(DisplayName = "流程库不引用宿主、节点、运行器与工具")]
    public void FlowLibraryStaysFreeOfHostNodeRunnerAndTool()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Flow",
            "Library",
            "Core",
            "Kuroe.Flow.Library.csproj");
        string host = Path.Combine(KuroeRoot, "Host");
        string nodes = Path.Combine(AbilityRoot, "Node");
        string runners = Path.Combine(AbilityRoot, "Runner");
        string tools = Path.Combine(AbilityRoot, "Tool");
        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.DoesNotContain(references, reference => IsUnder(reference, host));
        Assert.DoesNotContain(references, reference => IsUnder(reference, nodes));
        Assert.DoesNotContain(references, reference => IsUnder(reference, runners));
        Assert.DoesNotContain(references, reference => IsUnder(reference, tools));
    }

    [Fact(DisplayName = "流程库不引用控制实现")]
    public void FlowLibraryDoesNotReferenceControlImplementation()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Flow",
            "Library",
            "Core",
            "Kuroe.Flow.Library.csproj");
        string control = Path.Combine(KuroeRoot, "Flow", "Control", "Core");

        Assert.DoesNotContain(
            ProjectReferences(project),
            reference => IsUnder(reference, control));
    }

    [Fact(DisplayName = "流程区域不含任务与表现项目")]
    public void FlowAreaStaysFreeOfTaskAndPresentationProjects()
    {
        Assert.False(Directory.Exists(Path.Combine(KuroeRoot, "Flow", "TaskModel")), $"{Path.Combine(KuroeRoot, "Flow", "TaskModel")} 不应存在。");
        Assert.False(Directory.Exists(Path.Combine(KuroeRoot, "Flow", "Presentation")), $"{Path.Combine(KuroeRoot, "Flow", "Presentation")} 不应存在。");
    }

    [Fact(DisplayName = "图状态保存执行上下文而不是对象")]
    public void GraphStateStoresExecutionContextsNotObjects()
    {
        string file = Path.Combine(
            KuroeRoot,
            "Flow",
            "Control",
            "Core",
            "Runtime",
            "Graph",
            "GraphFlowState.cs");
        string text = File.ReadAllText(file);

        Assert.Contains("Dictionary<ExecutionId, GraphExecutionContext>", text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "流程实现按端口类别拆分文件")]
    public void FlowImplementationsSplitPortsByClass()
    {
        string graph = Path.Combine(KuroeRoot, "Flow", "Control", "Core", "Runtime", "Engine");
        string dialogue = Path.Combine(KuroeRoot, "Host", "Assistant", "Core", "Dialogue", "Flow");

        Assert.False(File.Exists(Path.Combine(graph, "GraphFlowFramework.cs")), $"{Path.Combine(graph, "GraphFlowFramework.cs")} 不应存在。");
        Assert.False(File.Exists(Path.Combine(dialogue, "DialogueFlowFramework.cs")), $"{Path.Combine(dialogue, "DialogueFlowFramework.cs")} 不应存在。");
        Assert.True(File.Exists(Path.Combine(graph, "GraphFlowIdentity.cs")), $"{Path.Combine(graph, "GraphFlowIdentity.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(graph, "GraphFlowSubmission.cs")), $"{Path.Combine(graph, "GraphFlowSubmission.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(graph, "GraphFlowStateBinder.cs")), $"{Path.Combine(graph, "GraphFlowStateBinder.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(graph, "GraphFlowControlFactory.cs")), $"{Path.Combine(graph, "GraphFlowControlFactory.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(graph, "GraphFlowPresentation.cs")), $"{Path.Combine(graph, "GraphFlowPresentation.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(graph, "GraphFlowRecordSource.cs")), $"{Path.Combine(graph, "GraphFlowRecordSource.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(dialogue, "DialogueFlowIdentity.cs")), $"{Path.Combine(dialogue, "DialogueFlowIdentity.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(dialogue, "DialogueFlowSubmission.cs")), $"{Path.Combine(dialogue, "DialogueFlowSubmission.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(dialogue, "DialogueFlowControlFactory.cs")), $"{Path.Combine(dialogue, "DialogueFlowControlFactory.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(dialogue, "DialogueFlowPresentation.cs")), $"{Path.Combine(dialogue, "DialogueFlowPresentation.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(dialogue, "DialogueFlowRecordSource.cs")), $"{Path.Combine(dialogue, "DialogueFlowRecordSource.cs")} 不存在。");
    }

    [Fact(DisplayName = "图侧契约与最终产出来自执行核的派生属性")]
    public void GraphExecutionReadsTheContractAndOutputFromTheUnit()
    {
        string runtime = Path.Combine(KuroeRoot, "Flow", "Control", "Core", "Runtime");
        string execution = File.ReadAllText(Path.Combine(runtime, "GraphExecution.cs"));
        string settling = File.ReadAllText(Path.Combine(runtime, "Graph", "TaskRuntime.cs"));
        string binder = File.ReadAllText(Path.Combine(runtime, "Engine", "GraphFlowStateBinder.cs"));

        Assert.Contains("=> ToContract(_unit.Contract);", execution, StringComparison.Ordinal);
        Assert.Contains("=> _unit.Output;", execution, StringComparison.Ordinal);
        Assert.Contains("execution.Contract.CannotComplete", settling, StringComparison.Ordinal);
        Assert.Contains("execution.Output", settling, StringComparison.Ordinal);
        Assert.DoesNotContain("execution.Contract", binder, StringComparison.Ordinal);
        Assert.DoesNotContain("execution.Output", binder, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "节点发布只携带执行结果中的已产出端口")]
    public void GraphPublicationCarriesOnlyProducedPorts()
    {
        string file = Path.Combine(
            KuroeRoot,
            "Flow",
            "Control",
            "Core",
            "Runtime",
            "Node",
            "RuntimeExecutable.cs");
        string text = File.ReadAllText(file);

        Assert.DoesNotContain("triggers[port.Name] = false;", text, StringComparison.Ordinal);
        Assert.Contains("foreach (ExecutionOutputValue value in output.Values)", text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "图执行接口命名为 IGraphExecution")]
    public void GraphExecutionInterfaceIsNamedIGraphExecution()
    {
        string execution = Path.Combine(
            KuroeRoot,
            "Flow",
            "Graph",
            "Contract",
            "RuntimeGraph",
            "Execution");

        Assert.True(File.Exists(Path.Combine(execution, "IGraphExecution.cs")), $"{Path.Combine(execution, "IGraphExecution.cs")} 不存在。");
        Assert.False(File.Exists(Path.Combine(execution, "IExecution.cs")), $"{Path.Combine(execution, "IExecution.cs")} 不应存在。");
        Assert.Contains(
            "interface IGraphExecution",
            File.ReadAllText(Path.Combine(execution, "IGraphExecution.cs")),
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "图源码不重复定义执行单元文件")]
    public void GraphSourcesDoNotRedefineExecutionUnitFiles()
    {
        string execution = Path.Combine(
            KuroeRoot,
            "Flow",
            "Graph",
            "Contract",
            "RuntimeGraph",
            "Execution");
        string[] duplicateFiles =
        [
            "ExecutionId.cs",
            "ExecutionState.cs",
            "ExecutionStates.cs",
            "ExecutionOutput.cs",
            "ExecutionOutputKind.cs",
            "ExecutionRestorePayload.cs",
        ];

        foreach (string file in duplicateFiles)
        {
            Assert.False(
                File.Exists(Path.Combine(execution, file)),
                $"{file} 与执行单元重复定义。");
        }
    }

    [Fact(DisplayName = "控制图只引用契约与图层")]
    public void ControlGraphReferencesOnlyContractAndGraphLayers()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Flow",
            "Control",
            "Core",
            "Kuroe.Flow.Control.csproj");
        string control = Path.Combine(KernelRoot, "Control", "Contract");
        string execution = Path.Combine(KernelRoot, "Execution", "Contract");
        string executionRecords = Path.Combine(KernelRoot, "Execution", "Record", "Contract");
        string catalog = Path.Combine(KuroeRoot, "Flow", "Catalog", "Contract");
        string graphRecords = Path.Combine(KuroeRoot, "Flow", "Record", "Contract");
        string nodes = Path.Combine(KuroeRoot, "Flow", "Graph", "Contract");
        string presentation = Path.Combine(KernelRoot, "Presentation", "Contract");
        string tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");
        string taskRecords = Path.Combine(KernelRoot, "TaskModel", "Record", "Contract");
        string description = Path.Combine(KuroeRoot, "FlowDescription", "Definition", "Contract");

        ReferencesStayUnder(
            project,
            "Kuroe.Flow.Control",
            "契约层、描述层与图记录",
            control,
            execution,
            executionRecords,
            catalog,
            graphRecords,
            nodes,
            presentation,
            tasks,
            taskRecords,
            description);
    }

    [Fact(DisplayName = "图控制不引用输入模块")]
    public void GraphControlDoesNotReferenceInput()
    {
        string project = Path.Combine(KuroeRoot, "Flow", "Control", "Core", "Kuroe.Flow.Control.csproj");
        string input = Path.Combine(KernelRoot, "Input");

        Assert.DoesNotContain(ProjectReferences(project), reference => IsUnder(reference, input));
    }

    [Fact(DisplayName = "流程区域不含代码流程")]
    public void FlowAreaStaysFreeOfCodeFlow()
    {
        string flow = Path.Combine(KuroeRoot, "Flow");
        string code = Path.Combine(KuroeRoot, "CodeFlow");

        Assert.NotEmpty(ProjectFiles(flow));
        foreach (string project in ProjectFiles(flow))
        {
            Assert.DoesNotContain(
                ProjectReferences(project),
                reference => IsUnder(reference, code));
        }
    }
}
