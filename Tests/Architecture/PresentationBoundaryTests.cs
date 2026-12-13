using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryAssertions;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>表现层契约边界：表现共享层只引用执行共享层与任务共享层，任务表现层只引用中性契约。</summary>
public sealed class PresentationBoundaryTests
{
    [Fact(DisplayName = "表现共享层只引用执行共享层与任务共享层")]
    public void Presentation_shared_project_stays_free_of_graph_and_control_references()
    {
        string project = Path.Combine(
            KernelRoot,
            "Presentation",
            "Shared",
            "Kuroe.Kernel.Presentation.Shared.csproj");

        string execution = Path.Combine(KernelRoot, "Execution", "Shared");
        string tasks = Path.Combine(KernelRoot, "Tasks", "Shared");

        ReferencesStayUnder(project, "Kuroe.Kernel.Presentation.Shared", "执行共享层与任务共享层", execution, tasks);
        ReferencesExclude(
            project,
            "Kuroe.Kernel.Presentation.Shared",
            "图、控制与输入区域",
            Path.Combine(KuroeRoot, "Flow"),
            Path.Combine(KuroeRoot, "Maf"),
            Path.Combine(KuroeRoot, "Host"),
            Path.Combine(KernelRoot, "Control"),
            Path.Combine(KernelRoot, "Input"),
            Path.Combine(KernelRoot, "Tasks", "Runtime"),
            Path.Combine(KernelRoot, "Tasks", "Presentation"));
    }

    [Fact(DisplayName = "任务表现层只引用中性契约")]
    public void Task_presentation_references_only_neutral_contracts()
    {
        string project = Path.Combine(
            KernelRoot,
            "Tasks",
            "Presentation",
            "Shared",
            "Kuroe.Kernel.Tasks.Presentation.Shared.csproj");
        string tasks = Path.Combine(KernelRoot, "Tasks", "Shared");
        string execution = Path.Combine(KernelRoot, "Execution", "Shared");
        string presentation = Path.Combine(KernelRoot, "Presentation", "Shared");

        ReferencesStayUnder(
            project,
            "Kuroe.Kernel.Tasks.Presentation.Shared",
            "中性契约",
            tasks,
            execution,
            presentation);
    }

    [Fact(DisplayName = "表现共享层持有表现段、页面形态与表现目录")]
    public void Presentation_shared_owns_sections_page_shapes_and_catalog()
    {
        string directory = Path.Combine(KernelRoot, "Presentation", "Shared");

        Assert.True(File.Exists(Path.Combine(directory, "FlowPresentationSection.cs")), "表现段类型不存在。");
        Assert.True(File.Exists(Path.Combine(directory, "FlowSectionElement.cs")), "表现元素类型不存在。");
        Assert.True(File.Exists(Path.Combine(directory, "FlowPageShapes.cs")), "页面形态常量不存在。");
        Assert.True(File.Exists(Path.Combine(directory, "IExecutionPresentationProvider.cs")), "执行表现提供者不存在。");
        Assert.True(File.Exists(Path.Combine(directory, "ExecutionPresentationCatalog.cs")), "表现目录不存在。");
    }

    [Fact(DisplayName = "表现共享层收拢报告负载读取与展示名")]
    public void Presentation_shared_owns_the_report_payload_reader_and_the_labels()
    {
        string directory = Path.Combine(KernelRoot, "Presentation", "Shared");
        string payload = Path.Combine(directory, "ExecutionReportPayload.cs");
        string labels = Path.Combine(directory, "ExecutionReportLabels.cs");

        Assert.True(File.Exists(payload), $"{payload} 不存在。");
        Assert.True(File.Exists(labels), $"{labels} 不存在。");
        Assert.Contains("ErrorOr<TPayload> Read<TPayload>", File.ReadAllText(payload), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "六种执行器各随执行器项目提供表现提供者")]
    public void Every_executor_ships_its_own_presentation_provider()
    {
        (string Directory, string File)[] providers =
        [
            (Path.Combine(AbilityRoot, "Runner", "Llm", "Core"), "LlmExecutionPresentationProvider.cs"),
            (Path.Combine(AbilityRoot, "Runner", "Command", "Core"), "CommandExecutionPresentationProvider.cs"),
            (Path.Combine(AbilityRoot, "Runner", "File", "Core"), "FileReadExecutionPresentationProvider.cs"),
            (Path.Combine(AbilityRoot, "Runner", "File", "Core"), "FileWriteExecutionPresentationProvider.cs"),
            (Path.Combine(AbilityRoot, "Runner", "Input", "Core"), "InputExecutionPresentationProvider.cs"),
            (Path.Combine(AbilityRoot, "Runner", "Approval", "Core"), "ApprovalExecutionPresentationProvider.cs"),
        ];

        foreach ((string directory, string name) in providers)
        {
            string file = Path.Combine(directory, name);

            Assert.True(File.Exists(file), $"{file} 不存在。");
            string text = File.ReadAllText(file);
            Assert.Contains(": IExecutionPresentationProvider", text, StringComparison.Ordinal);
            Assert.Contains("Executor =>", text, StringComparison.Ordinal);
        }
    }

    [Fact(DisplayName = "执行表现提供者不按执行器种类分支")]
    public void Presentation_providers_do_not_branch_on_the_executor_kind()
    {
        string[] files =
        [
            .. Directory
                .EnumerateFiles(AbilityRoot, "*ExecutionPresentationProvider.cs", SearchOption.AllDirectories)
                .Where(file => !IsBuildOutput(file)),
        ];

        Assert.Equal(6, files.Length);
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);

            Assert.DoesNotContain("switch", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Kind ==", text, StringComparison.Ordinal);
        }
    }

    [Fact(DisplayName = "流程装配处按身份登记内置执行表现提供者")]
    public void Flow_assembly_registers_the_builtin_presentation_providers()
    {
        string file = Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "GraphFlow",
            "Core",
            "NodeExecution",
            "FlowExecutionPresentations.cs");

        Assert.True(File.Exists(file), $"{file} 不存在。");

        string text = File.ReadAllText(file);
        Assert.Contains("Register(ExecutionPresentationCatalog presentations)", text, StringComparison.Ordinal);
        Assert.Contains("presentations.Register(provider)", text, StringComparison.Ordinal);

        string assembly = File.ReadAllText(Path.Combine(
            KuroeRoot,
            "Host",
            "FlowIntegration",
            "GraphFlow",
            "Core",
            "GraphFlowServiceCollectionExtensions.cs"));
        Assert.Contains("FlowExecutionPresentations.Register(composition.Presentations)", assembly, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "流程视图契约要求实现标识、页面形态与表现段")]
    public void Flow_view_contract_requires_implementation_page_and_sections()
    {
        string file = Path.Combine(KernelRoot, "Presentation", "Shared", "IFlowView.cs");
        string text = File.ReadAllText(file);

        Assert.Contains("FlowImplementation Implementation", text, StringComparison.Ordinal);
        Assert.Contains("FlowPageShape Page", text, StringComparison.Ordinal);
        Assert.Contains("IReadOnlyList<FlowPresentationSection> Sections", text, StringComparison.Ordinal);

        string template = File.ReadAllText(Path.Combine(KernelRoot, "Presentation", "Shared", "FlowTemplateView.cs"));
        Assert.Contains("FlowImplementation Implementation", template, StringComparison.Ordinal);
        Assert.DoesNotContain("FlowImplementation?", template, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "执行详情给出输出项并在表现段失败时保留通用项")]
    public void Execution_detail_owns_output_and_error_items()
    {
        string detail = File.ReadAllText(Path.Combine(KuroeRoot, "Console", "Presentation", "ExecutionDetail.cs"));
        string timeline = File.ReadAllText(Path.Combine(KuroeRoot, "Console", "Presentation", "ProcessTimeline.cs"));

        Assert.Contains("ProcessTimeline.ForExecution", detail, StringComparison.Ordinal);
        Assert.DoesNotContain("Truncation", detail, StringComparison.Ordinal);
        Assert.Contains("\"输出 0 个\"", timeline, StringComparison.Ordinal);
        Assert.Contains("\"执行器表现\"", timeline, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "执行报告来源与记录捕获核对执行器身份")]
    public void Report_identity_is_checked_at_the_source_and_the_record()
    {
        string source = File.ReadAllText(Path.Combine(
            KernelRoot, "Execution", "Shared", "Report", "ExecutionReportSource.cs"));
        string capture = File.ReadAllText(Path.Combine(
            KernelRoot, "Execution", "Records", "Shared", "ExecutionRecordCapture.cs"));

        Assert.Contains("report.Executor != _executor", source, StringComparison.Ordinal);
        Assert.Contains("snapshot.Report.Executor != snapshot.Request.Executor", capture, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "树节点携带并映射语义色调")]
    public void Tree_nodes_carry_and_map_semantic_tones()
    {
        string node = File.ReadAllText(Path.Combine(KuroeRoot, "Console", "Ports", "PageTree.cs"));
        string mapping = File.ReadAllText(Path.Combine(KuroeRoot, "Console", "Presentation", "PageSegments.cs"));

        Assert.Contains("Tone Tone = Tone.Normal", node, StringComparison.Ordinal);
        Assert.Contains("Tone: ToneOf(node.Tone)", mapping, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "表现目录按执行器身份登记并在启动期校验")]
    public void Catalog_registers_by_executor_identity_and_verifies_at_startup()
    {
        string file = Path.Combine(KernelRoot, "Presentation", "Shared", "ExecutionPresentationCatalog.cs");
        string text = File.ReadAllText(file);

        Assert.Contains("Register(IExecutionPresentationProvider provider)", text, StringComparison.Ordinal);
        Assert.Contains("Verify(IEnumerable<ExecutorIdentity> required)", text, StringComparison.Ordinal);
        Assert.Contains("Section(ExecutionSnapshot snapshot)", text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "控制台页面契约不持任务与执行快照也不引用界面库")]
    public void Console_page_contract_stays_free_of_snapshots_and_ui_libraries()
    {
        string directory = Path.Combine(KuroeRoot, "Console");
        string[] contracts =
        [
            Path.Combine(directory, "Ports", "PageDocument.cs"),
            Path.Combine(directory, "Ports", "PageViewModel.cs"),
            Path.Combine(directory, "Ports", "PageSegment.cs"),
            Path.Combine(directory, "Ports", "PageTimeline.cs"),
            Path.Combine(directory, "Ports", "IPageContent.cs"),
            Path.Combine(directory, "Ports", "PageCommandContext.cs"),
        ];

        foreach (string file in contracts)
        {
            Assert.True(File.Exists(file), $"{file} 不存在。");
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("Terminal.Gui", text, StringComparison.Ordinal);
        }

        // 页面文档与页面 ViewModel 只给形态与内容段，任务与执行快照只进命令上下文
        string document = File.ReadAllText(contracts[0]);
        string viewModel = File.ReadAllText(contracts[1]);
        Assert.DoesNotContain("TaskSnapshot", document, StringComparison.Ordinal);
        Assert.DoesNotContain("ExecutionSnapshot", document, StringComparison.Ordinal);
        Assert.DoesNotContain("TaskSnapshot", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("ExecutionSnapshot", viewModel, StringComparison.Ordinal);
        Assert.Contains("PageCommandContext Context", document, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "页面段与表现段映射、页面形态选择各有一处实现")]
    public void Segment_mapping_and_page_shape_selection_each_live_in_one_place()
    {
        string directory = Path.Combine(KuroeRoot, "Console", "Presentation");
        string segments = Path.Combine(directory, "PageSegments.cs");
        string shapes = Path.Combine(directory, "PageShapeRegistry.cs");

        Assert.True(File.Exists(segments), $"{segments} 不存在。");
        Assert.True(File.Exists(shapes), $"{shapes} 不存在。");

        string segmentText = File.ReadAllText(segments);
        Assert.Contains("FlowSectionElement.Field", segmentText, StringComparison.Ordinal);
        Assert.Contains("FlowSectionElement.Table", segmentText, StringComparison.Ordinal);
        Assert.Contains("FlowSectionElement.Tree", segmentText, StringComparison.Ordinal);
        Assert.DoesNotContain("Terminal.Gui", segmentText, StringComparison.Ordinal);

        string shapeText = File.ReadAllText(shapes);
        Assert.Contains("FlowPageShape shape", shapeText, StringComparison.Ordinal);
        Assert.Contains("FlowPageShapes.Chat", shapeText, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "页面形态注册表登记唯一形态，启动期按模板形态校验")]
    public void The_page_shape_registry_registers_unique_shapes_and_verifies_at_startup()
    {
        string directory = Path.Combine(KuroeRoot, "Console", "Presentation");
        string registry = Path.Combine(directory, "PageShapeRegistry.cs");

        Assert.True(File.Exists(registry), $"{registry} 不存在。");
        string text = File.ReadAllText(registry);
        Assert.Contains("Register(IPageShapeConstructor constructor)", text, StringComparison.Ordinal);
        Assert.Contains("Verify(IEnumerable<FlowPageShape> required)", text, StringComparison.Ordinal);
        Assert.Contains("Of(", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Terminal.Gui", text, StringComparison.Ordinal);

        // 启动期按流程模板用到的形态校验注册表，缺形态即拒绝启动
        string session = File.ReadAllText(Path.Combine(KuroeRoot, "Console", "TuiSession.cs"));
        Assert.Contains("shapes.Value.Verify(", session, StringComparison.Ordinal);
        Assert.Contains("template.Page", session, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "执行器与流程实现不引用 Console")]
    public void Executors_and_flow_implementations_stay_free_of_console()
    {
        string console = Path.Combine(KuroeRoot, "Console");

        foreach (string root in new[]
        {
            Path.Combine(KuroeRoot, "Flow"),
            Path.Combine(KuroeRoot, "Maf"),
            Path.Combine(AbilityRoot, "Node"),
            Path.Combine(AbilityRoot, "Runner"),
            Path.Combine(KuroeRoot, "Host", "Assistant"),
        })
        {
            Assert.NotEmpty(ProjectFiles(root));
            foreach (string project in ProjectFiles(root))
            {
                Assert.DoesNotContain(
                    ProjectReferences(project),
                    reference => IsUnder(reference, console));
            }
        }
    }
}