using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryAssertions;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>流程区域边界：共享层是纯模型，节点与图各自持有实现，流程区域与代码流程互不引用。</summary>
public sealed class FlowAreaTests
{
    [Fact(DisplayName = "图流程装配不引用执行核")]
    public void Graph_flow_does_not_reference_execution_core()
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
    public void Node_projects_do_not_reference_flow_implementation()
    {
        string nodes = Path.Combine(AbilityRoot, "Node");
        string execution = Path.Combine(KernelRoot, "Execution", "Core");
        string flow = Path.Combine(KuroeRoot, "Kernel", "Tasks", "Runtime");
        string graphRecords = Path.Combine(KuroeRoot, "Flow", "Records");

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
    public void Graph_flow_references_graph_shared()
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
            "Shared",
            "Kuroe.Flow.Graph.Shared.csproj");

        Assert.Contains(graphShared, ProjectReferences(project));
    }

    [Fact(DisplayName = "图共享层只引用描述与契约层")]
    public void Graph_shared_project_references_only_contract_layers()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Flow",
            "Graph",
            "Shared",
            "Kuroe.Flow.Graph.Shared.csproj");
        string tasks = Path.Combine(KernelRoot, "Tasks", "Shared");
        string execution = Path.Combine(KernelRoot, "Execution", "Shared");
        string description = Path.Combine(KuroeRoot, "FlowDescription", "Definition", "Shared");

        ReferencesStayUnder(project, "Kuroe.Flow.Graph.Shared", "描述、契约层与执行共享层", tasks, execution, description);
    }

    [Fact(DisplayName = "图编译引用语义层与描述契约")]
    public void Flow_compilation_references_description_semantics()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Flow",
            "Compilation",
            "Core",
            "Kuroe.Flow.Compilation.csproj");
        string description = Path.Combine(KuroeRoot, "FlowDescription", "Description", "Shared");
        string definition = Path.Combine(KuroeRoot, "FlowDescription", "Definition", "Shared");
        string compilation = Path.Combine(KuroeRoot, "FlowDescription", "Compilation", "Core");
        string semantics = Path.Combine(KuroeRoot, "FlowDescription", "Semantics", "Shared");
        string graph = Path.Combine(KuroeRoot, "Flow", "Graph", "Shared");
        string tasks = Path.Combine(KernelRoot, "Tasks", "Shared");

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
    public void Flow_projects_do_not_reference_host_root()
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
    public void Flow_library_stays_free_of_host_node_runner_and_tool()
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
    public void Flow_library_does_not_reference_control_implementation()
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
    public void Flow_area_stays_free_of_task_and_presentation_projects()
    {
        Assert.False(Directory.Exists(Path.Combine(KuroeRoot, "Flow", "Tasks")), $"{Path.Combine(KuroeRoot, "Flow", "Tasks")} 不应存在。");
        Assert.False(Directory.Exists(Path.Combine(KuroeRoot, "Flow", "Presentation")), $"{Path.Combine(KuroeRoot, "Flow", "Presentation")} 不应存在。");
    }

    [Fact(DisplayName = "图状态保存执行上下文而不是对象")]
    public void Graph_state_stores_execution_contexts_not_objects()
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
    public void Flow_implementations_split_ports_by_class()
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
    public void Graph_execution_reads_the_contract_and_output_from_the_unit()
    {
        string runtime = Path.Combine(KuroeRoot, "Flow", "Control", "Core", "Runtime");
        string execution = File.ReadAllText(Path.Combine(runtime, "GraphExecution.cs"));
        string settling = File.ReadAllText(Path.Combine(runtime, "Graph", "TaskRuntime.cs"));
        string binder = File.ReadAllText(Path.Combine(runtime, "Engine", "GraphFlowStateBinder.cs"));

        Assert.Contains("=> ToContract(_unit.Contract);", execution, StringComparison.Ordinal);
        Assert.Contains("=> _unit.Output;", execution, StringComparison.Ordinal);
        Assert.Contains("execution.Contract.CannotComplete", settling, StringComparison.Ordinal);
        Assert.Contains("execution.Output", settling, StringComparison.Ordinal);
        Assert.DoesNotContain(".Contract", binder, StringComparison.Ordinal);
        Assert.DoesNotContain(".Output", binder, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "节点发布只携带执行结果中的已产出端口")]
    public void Graph_publication_carries_only_produced_ports()
    {
        string file = Path.Combine(
            KuroeRoot,
            "Flow",
            "Control",
            "Core",
            "Runtime",
            "Nodes",
            "RuntimeExecutable.cs");
        string text = File.ReadAllText(file);

        Assert.DoesNotContain("triggers[port.Name] = false;", text, StringComparison.Ordinal);
        Assert.Contains("foreach (ExecutionOutputValue value in output.Values)", text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "图执行接口命名为 IGraphExecution")]
    public void Graph_execution_interface_is_named_IGraphExecution()
    {
        string execution = Path.Combine(
            KuroeRoot,
            "Flow",
            "Graph",
            "Shared",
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
    public void Graph_sources_do_not_redefine_execution_unit_files()
    {
        string execution = Path.Combine(
            KuroeRoot,
            "Flow",
            "Graph",
            "Shared",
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
    public void Control_graph_references_only_contract_and_graph_layers()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Flow",
            "Control",
            "Core",
            "Kuroe.Flow.Control.csproj");
        string control = Path.Combine(KernelRoot, "Control", "Shared");
        string execution = Path.Combine(KernelRoot, "Execution", "Shared");
        string executionRecords = Path.Combine(KernelRoot, "Execution", "Records", "Shared");
        string catalog = Path.Combine(KuroeRoot, "Flow", "Catalog", "Shared");
        string graphRecords = Path.Combine(KuroeRoot, "Flow", "Records", "Shared");
        string nodes = Path.Combine(KuroeRoot, "Flow", "Graph", "Shared");
        string presentation = Path.Combine(KernelRoot, "Presentation", "Shared");
        string tasks = Path.Combine(KernelRoot, "Tasks", "Shared");
        string taskRecords = Path.Combine(KernelRoot, "Tasks", "Records", "Shared");
        string description = Path.Combine(KuroeRoot, "FlowDescription", "Definition", "Shared");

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
    public void Graph_control_does_not_reference_input()
    {
        string project = Path.Combine(KuroeRoot, "Flow", "Control", "Core", "Kuroe.Flow.Control.csproj");
        string input = Path.Combine(KernelRoot, "Input");

        Assert.DoesNotContain(ProjectReferences(project), reference => IsUnder(reference, input));
    }

    [Fact(DisplayName = "流程区域不含代码流程")]
    public void Flow_area_stays_free_of_code_flow()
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
