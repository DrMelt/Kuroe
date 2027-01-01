using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryAssertions;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>表现与代码接口的边界：内核只给事实视图，执行器只给中性解码，展示层只依赖代码接口，页面装配与呈现都在展示层。</summary>
public sealed class PresentationBoundaryTests
{
    [Fact(DisplayName = "表现共享层只引用执行共享层与任务共享层")]
    public void PresentationSharedProjectStaysFreeOfGraphAndControlReferences()
    {
        string project = Path.Combine(
            KernelRoot,
            "Presentation",
            "Contract",
            "Kuroe.Kernel.Presentation.Contract.csproj");

        string execution = Path.Combine(KernelRoot, "Execution", "Contract");
        string tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");

        ReferencesStayUnder(project, "Kuroe.Kernel.Presentation.Contract", "执行共享层与任务共享层", execution, tasks);
        ReferencesExclude(
            project,
            "Kuroe.Kernel.Presentation.Contract",
            "图、控制与输入区域",
            Path.Combine(KuroeRoot, "Engine", "Flow"),
            Path.Combine(KuroeRoot, "Engine", "Maf"),
            Path.Combine(KuroeRoot, "Engine", "Host"),
            Path.Combine(KernelRoot, "Control"),
            Path.Combine(KernelRoot, "Input"),
            Path.Combine(KernelRoot, "TaskModel", "Runtime"),
            Path.Combine(KernelRoot, "TaskModel", "Presentation"));
    }

    [Fact(DisplayName = "任务表现层只引用中性契约")]
    public void TaskPresentationReferencesOnlyNeutralContracts()
    {
        string project = Path.Combine(
            KernelRoot,
            "TaskModel",
            "Presentation",
            "Contract",
            "Kuroe.Kernel.TaskModel.Presentation.Contract.csproj");
        string tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");
        string execution = Path.Combine(KernelRoot, "Execution", "Contract");
        string presentation = Path.Combine(KernelRoot, "Presentation", "Contract");

        ReferencesStayUnder(
            project,
            "Kuroe.Kernel.TaskModel.Presentation.Contract",
            "中性契约",
            tasks,
            execution,
            presentation);
    }

    [Fact(DisplayName = "内核表现契约只保留流程事实，不含页面形态与呈现")]
    public void KernelPresentationContractKeepsOnlyFlowFacts()
    {
        string directory = Path.Combine(KernelRoot, "Presentation", "Contract");

        foreach (string removed in new[]
        {
            "FlowPresentationSection.cs",
            "FlowSectionElement.cs",
            "FlowSectionNode.cs",
            "FlowPageShapes.cs",
            "FlowPageShape.cs",
            "FlowTone.cs",
            "FlowInputPresentation.cs",
            "IExecutionPresentationProvider.cs",
            "ExecutionPresentationCatalog.cs",
            "ExecutionReportPayload.cs",
            "ExecutionReportLabels.cs",
            "InfoLabels.cs",
            "RecordText.cs",
        })
        {
            Assert.False(File.Exists(Path.Combine(directory, removed)), $"{removed} 应已移出内核。");
        }

        string view = File.ReadAllText(Path.Combine(directory, "IFlowView.cs"));
        Assert.Contains("FlowImplementation Implementation", view, StringComparison.Ordinal);
        Assert.DoesNotContain("FlowPageShape", view, StringComparison.Ordinal);
        Assert.DoesNotContain("FlowPresentationSection", view, StringComparison.Ordinal);
        Assert.DoesNotContain("Sections", view, StringComparison.Ordinal);
        string template = File.ReadAllText(Path.Combine(directory, "FlowTemplateView.cs"));
        Assert.Contains("FlowImplementation Implementation", template, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "执行报告解码契约只产出中性数据")]
    public void ReportDecodeContractProducesNeutralData()
    {
        string directory = Path.Combine(KernelRoot, "Execution", "Contract", "Report");
        string decoder = Path.Combine(directory, "ExecutionReportDecoder.cs");
        string read = Path.Combine(directory, "ExecutionReportRead.cs");

        Assert.True(File.Exists(decoder), $"{decoder} 不存在。");
        Assert.True(File.Exists(read), $"{read} 不存在。");
        string text = File.ReadAllText(decoder);
        Assert.Contains("IExecutionReportDecoder", text, StringComparison.Ordinal);
        Assert.Contains("ExecutionReportData", text, StringComparison.Ordinal);
        Assert.Contains("ExecutionReportDecoderCatalog", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Tone", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Page", text, StringComparison.Ordinal);
        string readText = File.ReadAllText(read);
        Assert.Contains("ErrorOr<TPayload> ReadPayload<TPayload>", readText, StringComparison.Ordinal);
        Assert.Contains("Func<ExecutionData, TPayload>", readText, StringComparison.Ordinal);
        Assert.DoesNotContain("JsonSerializer", readText, StringComparison.Ordinal);
        Assert.DoesNotContain("JsonTypeInfo", readText, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "十种执行器各随执行器项目提供报告解码器")]
    public void EveryExecutorShipsItsOwnReportDecoder()
    {
        (string Directory, string File)[] decoders =
        [
            (Path.Combine(AbilityRoot, "Runner", "Llm", "Core"), "LlmExecutionReportDecoder.cs"),
            (Path.Combine(AbilityRoot, "Runner", "Command", "Core"), "CommandExecutionReportDecoder.cs"),
            (Path.Combine(AbilityRoot, "Runner", "File", "Core"), "FileReadExecutionReportDecoder.cs"),
            (Path.Combine(AbilityRoot, "Runner", "File", "Core"), "FileWriteExecutionReportDecoder.cs"),
            (Path.Combine(AbilityRoot, "Runner", "Input", "Core"), "InputExecutionReportDecoder.cs"),
            (Path.Combine(AbilityRoot, "Runner", "Approval", "Core"), "ApprovalExecutionReportDecoder.cs"),
            (Path.Combine(AbilityRoot, "Runner", "GitHub", "Core"), "GitHubExecutionReportDecoder.cs"),
            (Path.Combine(AbilityRoot, "Runner", "GitLab", "Core"), "GitLabExecutionReportDecoder.cs"),
            (Path.Combine(AbilityRoot, "Runner", "Forgejo", "Core"), "ForgejoExecutionReportDecoder.cs"),
            (Path.Combine(AbilityRoot, "Runner", "Gitea", "Core"), "GiteaExecutionReportDecoder.cs"),
        ];

        foreach ((string directory, string name) in decoders)
        {
            string file = Path.Combine(directory, name);

            Assert.True(File.Exists(file), $"{file} 不存在。");
            string text = File.ReadAllText(file);
            Assert.Contains(": IExecutionReportDecoder", text, StringComparison.Ordinal);
            Assert.Contains("Executor =>", text, StringComparison.Ordinal);
            Assert.DoesNotContain("IExecutionPresentationProvider", text, StringComparison.Ordinal);
        }
    }

    [Fact(DisplayName = "执行报告解码器不按执行器种类分支")]
    public void ReportDecodersDoNotBranchOnTheExecutorKind()
    {
        string[] files =
        [
            .. Directory
                .EnumerateFiles(AbilityRoot, "*ExecutionReportDecoder.cs", SearchOption.AllDirectories)
                .Where(file => !IsBuildOutput(file)),
        ];

        Assert.Equal(10, files.Length);
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);

            Assert.DoesNotContain("switch", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Kind ==", text, StringComparison.Ordinal);
        }
    }

    [Fact(DisplayName = "流程装配处按身份登记内置执行报告解码器")]
    public void FlowAssemblyRegistersTheBuiltinReportDecoders()
    {
        string file = Path.Combine(
            KuroeRoot,
            "Engine", "Host",
            "FlowIntegration",
            "GraphFlow",
            "Core",
            "NodeExecution",
            "ExecutionReportDecoders.cs");

        Assert.True(File.Exists(file), $"{file} 不存在。");

        string text = File.ReadAllText(file);
        Assert.Contains("Register(ExecutionReportDecoderCatalog reportDecoders)", text, StringComparison.Ordinal);
        Assert.Contains("reportDecoders.Register(decoder)", text, StringComparison.Ordinal);

        string assembly = File.ReadAllText(Path.Combine(
            KuroeRoot,
            "Engine", "Host",
            "FlowIntegration",
            "GraphFlow",
            "Core",
            "GraphFlowServiceCollectionExtensions.cs"));
        Assert.Contains("ExecutionReportDecoders.Register(composition.ReportDecoders)", assembly, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "代码接口契约不依赖内核且只引用错误库与共享模型")]
    public void ApplicationContractReferencesNoProjects()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Application",
            "Contract",
            "Kuroe.Application.Contract.csproj");
        string model = Path.Combine(KuroeRoot, "Application", "Model", "Kuroe.Application.Model.csproj");

        Assert.Equal([model], ProjectReferences(project));
        string[] files = [.. Directory.EnumerateFiles(DirectoryOf(project), "*.cs")];
        Assert.NotEmpty(files);
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("Kuroe.Kernel", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Kuroe.Host", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Kuroe.Flow", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Kuroe.Maf", text, StringComparison.Ordinal);
        }
    }

    [Fact(DisplayName = "展示契约与展示层不引用内核")]
    public void PresentationProjectsReferenceOnlyTheCodeInterface()
    {
        string contractProject = Path.Combine(
            KuroeRoot,
            "Presentation",
            "Contract",
            "Kuroe.Presentation.Contract.csproj");
        string coreProject = Path.Combine(
            KuroeRoot,
            "Presentation",
            "Core",
            "Kuroe.Presentation.csproj");
        string clientContract = Path.Combine(KuroeRoot, "Transport", "Client", "Contract");
        string model = Path.Combine(KuroeRoot, "Application", "Model");
        string presentationContract = Path.Combine(KuroeRoot, "Presentation", "Contract");

        ReferencesStayUnder(
            contractProject,
            "Kuroe.Presentation.Contract",
            "共享模型",
            model);
        ReferencesStayUnder(
            coreProject,
            "Kuroe.Presentation",
            "客户端契约、共享模型与展示契约",
            clientContract,
            model,
            presentationContract);
        foreach (string project in new[] { contractProject, coreProject })
        {
            string[] files = [.. Directory.EnumerateFiles(DirectoryOf(project), "*.cs")];
            foreach (string file in files)
            {
                string text = File.ReadAllText(file);
                Assert.DoesNotContain("Kuroe.Kernel", text, StringComparison.Ordinal);
                Assert.DoesNotContain("Kuroe.Host", text, StringComparison.Ordinal);
                Assert.DoesNotContain("Terminal.Gui", text, StringComparison.Ordinal);
            }
        }
    }

    [Fact(DisplayName = "执行数据来源在执行核附加时核对执行器身份")]
    public void DataSourceIdentityIsCheckedWhenAttached()
    {
        string source = File.ReadAllText(Path.Combine(
            KernelRoot, "Execution", "Contract", "Runtime", "IExecutionDataSource.cs"));
        string instance = File.ReadAllText(Path.Combine(
            KernelRoot, "Execution", "Core", "ExecutionInstance.cs"));

        Assert.Contains("ExecutorIdentity Executor", source, StringComparison.Ordinal);
        Assert.Contains("source.Executor != Request.Executor", instance, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "页面契约不持任务与执行快照的界面引用，只依赖代码接口类型")]
    public void PageContractReferencesOnlyTheCodeInterface()
    {
        string directory = Path.Combine(KuroeRoot, "Presentation", "Contract");
        string[] contracts =
        [
            Path.Combine(directory, "PageDocument.cs"),
            Path.Combine(directory, "PageContent.cs"),
            Path.Combine(directory, "PageSegment.cs"),
            Path.Combine(directory, "PageTimeline.cs"),
            Path.Combine(directory, "IPageContent.cs"),
            Path.Combine(directory, "PageCommandContext.cs"),
        ];

        foreach (string file in contracts)
        {
            Assert.True(File.Exists(file), $"{file} 不存在。");
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("Terminal.Gui", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Kuroe.Kernel", text, StringComparison.Ordinal);
        }

        string document = File.ReadAllText(contracts[0]);
        Assert.DoesNotContain("TaskSnapshot", document, StringComparison.Ordinal);
        Assert.DoesNotContain("ExecutionSnapshot", document, StringComparison.Ordinal);
        Assert.Contains("PageCommandContext Context", document, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "页面段映射与流程事实段装配各有一处实现")]
    public void SegmentMappingAndFlowSectionBuildingEachLiveInOnePlace()
    {
        string directory = Path.Combine(KuroeRoot, "Presentation", "Core");
        string segments = Path.Combine(directory, "PageSegments.cs");
        string sections = Path.Combine(directory, "FlowSections.cs");

        Assert.True(File.Exists(segments), $"{segments} 不存在。");
        Assert.True(File.Exists(sections), $"{sections} 不存在。");

        string segmentText = File.ReadAllText(segments);
        Assert.Contains("PresentationElement.Field", segmentText, StringComparison.Ordinal);
        Assert.Contains("PresentationElement.Table", segmentText, StringComparison.Ordinal);
        Assert.Contains("PresentationElement.Tree", segmentText, StringComparison.Ordinal);
        Assert.DoesNotContain("Terminal.Gui", segmentText, StringComparison.Ordinal);

        string sectionText = File.ReadAllText(sections);
        Assert.Contains("PresentationSection", sectionText, StringComparison.Ordinal);
        Assert.Contains("FlowAttributeView", sectionText, StringComparison.Ordinal);
        Assert.DoesNotContain("Terminal.Gui", sectionText, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "页面形态注册表已删除，页面直接给出块、对话与表单形态")]
    public void NoPageShapeRegistryRemains()
    {
        string console = Path.Combine(KuroeRoot, "Entry", "Console");
        string presentation = Path.Combine(KuroeRoot, "Presentation");

        Assert.False(File.Exists(Path.Combine(console, "Presentation", "PageShapeRegistry.cs")));
        Assert.False(File.Exists(Path.Combine(presentation, "Core", "PageShapeRegistry.cs")));
        Assert.False(File.Exists(Path.Combine(KuroeRoot, "Engine", "Kernel", "Presentation", "Contract", "FlowPageShape.cs")));
    }

    [Fact(DisplayName = "控制台视图模型不引用界面库且不承载进程记录格式")]
    public void ConsoleViewModelStaysFreeOfUiLibrariesAndRecordFormats()
    {
        string directory = Path.Combine(KuroeRoot, "Entry", "Console", "ViewModel");

        Assert.True(Directory.Exists(directory), $"{directory} 不存在。");
        string[] files = [.. Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)];
        Assert.NotEmpty(files);
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("Terminal.Gui", text, StringComparison.Ordinal);
            Assert.DoesNotContain("kuroe.record.", text, StringComparison.Ordinal);
            Assert.DoesNotContain("ProcessRecordChange", text, StringComparison.Ordinal);
        }
    }

    [Fact(DisplayName = "执行器与流程实现不引用 Console、展示层与代码接口")]
    public void ExecutorsAndFlowImplementationsStayFreeOfPresentationAndConsole()
    {
        string console = Path.Combine(KuroeRoot, "Entry", "Console");
        string presentation = Path.Combine(KuroeRoot, "Presentation");

        foreach (string root in new[]
        {
            Path.Combine(KuroeRoot, "Engine", "Flow"),
            Path.Combine(KuroeRoot, "Engine", "Maf"),
            Path.Combine(AbilityRoot, "Node"),
            Path.Combine(AbilityRoot, "Runner"),
            Path.Combine(KuroeRoot, "Engine", "Host", "Assistant"),
        })
        {
            Assert.NotEmpty(ProjectFiles(root));
            foreach (string project in ProjectFiles(root))
            {
                Assert.DoesNotContain(
                    ProjectReferences(project),
                    reference => IsUnder(reference, console) || IsUnder(reference, presentation));
            }
        }
    }
}
