using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryAssertions;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>控制模块边界：控制契约只描述流程视图与命令，流程运行时留在 Kernel 自己的项目内。</summary>
public sealed class KernelControlTests
{
    [Fact(DisplayName = "流程运行期独立成项目")]
    public void FlowRuntimeLivesInItsOwnProject()
    {
        string runtime = Path.Combine(KuroeRoot, "Engine", "Kernel", "Control", "Runtime", "FlowRuntime.cs");
        string project = Path.Combine(KuroeRoot, "Engine", "Kernel", "Control", "Runtime", "Kuroe.Kernel.Control.Runtime.csproj");
        string old = Path.Combine(
            KuroeRoot,
            "Engine", "Flow",
            "Control",
            "Core",
            "Runtime",
            "Engine",
            "FlowRuntime.cs");

        Assert.True(File.Exists(runtime), $"{runtime} 不存在。");
        Assert.True(File.Exists(project), $"{project} 不存在。");
        Assert.False(File.Exists(old), $"{old} 不应存在。");

        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Flow", "Control", "Core")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Flow", "Graph")));
    }

    [Fact(DisplayName = "流程恢复按身份解析")]
    public void FlowRestoreResolvesByIdentity()
    {
        string framework = Path.Combine(
            KernelRoot,
            "Control",
            "Contract",
            "IFlowIdentity.cs");
        string contract = Path.Combine(
            KernelRoot,
            "Control",
            "Contract",
            "IFlowProviderSource.cs");
        string source = Path.Combine(
            KuroeRoot,
            "Engine", "Kernel",
            "TaskModel",
            "Runtime",
            "FlowProviderSource.cs");
        string restore = Path.Combine(
            KuroeRoot,
            "Engine", "Kernel",
            "TaskModel",
            "Runtime",
            "Persistence",
            "TaskRestoreRuntime.cs");

        Assert.Contains("Claims(FlowIdentity identity)", File.ReadAllText(framework), StringComparison.Ordinal);
        Assert.Contains("Find(FlowIdentity identity)", File.ReadAllText(contract), StringComparison.Ordinal);
        Assert.Contains("Find(record.Flow.Identity)", File.ReadAllText(restore), StringComparison.Ordinal);
        Assert.Contains("Claims(identity)", File.ReadAllText(source), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "控制共享层只引用中性契约")]
    public void ControlSharedProjectReferencesOnlyNeutralContracts()
    {
        string project = Path.Combine(
            KernelRoot,
            "Control",
            "Contract",
            "Kuroe.Kernel.Control.Contract.csproj");
        string tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");
        string tasksPresentation = Path.Combine(KernelRoot, "TaskModel", "Presentation", "Contract");
        string tasksRecords = Path.Combine(KernelRoot, "TaskModel", "Record", "Contract");
        string execution = Path.Combine(KernelRoot, "Execution", "Contract");
        string presentation = Path.Combine(KernelRoot, "Presentation", "Contract");

        ReferencesStayUnder(
            project,
            "Kuroe.Kernel.Control.Contract",
            "中性契约",
            tasks,
            tasksPresentation,
            tasksRecords,
            execution,
            presentation);

        Assert.DoesNotContain(
            ProjectReferences(project),
            reference => IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Flow")));
    }

    [Fact(DisplayName = "任务流程视图暴露待处理步骤")]
    public void TaskFlowViewExposesPendingSteps()
    {
        string file = Path.Combine(KernelRoot, "Control", "Contract", "ITaskFlowView.cs");

        Assert.Contains("Pending", File.ReadAllText(file), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "流程运行期只引用中性契约")]
    public void FlowRuntimeReferencesOnlyNeutralContracts()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Engine", "Kernel",
            "Control",
            "Runtime",
            "Kuroe.Kernel.Control.Runtime.csproj");
        string control = Path.Combine(KernelRoot, "Control", "Contract");
        string execution = Path.Combine(KernelRoot, "Execution", "Contract");
        string tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");
        string taskPresentation = Path.Combine(KernelRoot, "TaskModel", "Presentation", "Contract");
        string presentation = Path.Combine(KernelRoot, "Presentation", "Contract");

        ReferencesStayUnder(
            project,
            "Kuroe.Kernel.Control.Runtime",
            "中性契约",
            control,
            execution,
            tasks,
            taskPresentation,
            presentation);
    }

    [Fact(DisplayName = "输入端口承载接受、拒绝、待处理与交付")]
    public void InputPortsOwnAcceptDeclinePendingAndDeliver()
    {
        string channel = Path.Combine(KernelRoot, "Input", "Contract", "IInputChannel.cs");
        string delivery = Path.Combine(KernelRoot, "Input", "Contract", "IInputDelivery.cs");

        Assert.False(File.Exists(Path.Combine(KernelRoot, "Control", "Contract", "IFlowAdvance.cs")), $"{Path.Combine(KernelRoot, "Control", "Contract", "IFlowAdvance.cs")} 不应存在。");
        Assert.Contains("Accept", File.ReadAllText(channel), StringComparison.Ordinal);
        Assert.Contains("Decline", File.ReadAllText(channel), StringComparison.Ordinal);
        Assert.Contains("Pending", File.ReadAllText(delivery), StringComparison.Ordinal);
        Assert.Contains("Deliver", File.ReadAllText(delivery), StringComparison.Ordinal);
        Assert.False(
            File.Exists(Path.Combine(KernelRoot, "Control", "Contract", "IFlowInputControl.cs")));
    }

    [Fact(DisplayName = "流程不提供重新执行契约")]
    public void FlowRerunContractDoesNotExist()
    {
        string file = Path.Combine(KernelRoot, "Control", "Contract", "IFlowRerun.cs");

        Assert.False(File.Exists(file), $"{file} 不应存在。");
    }

    [Fact(DisplayName = "流程模板目录使用提供方来源")]
    public void FlowTemplateCatalogUsesProviderSources()
    {
        string catalog = Path.Combine(KuroeRoot, "Engine", "Kernel", "Control", "Runtime", "FlowTemplateCatalog.cs");
        string catalogText = File.ReadAllText(catalog);

        Assert.Contains("IFlowTemplateSource", catalogText, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "流程控制通过网关运行与恢复")]
    public void FlowControlUsesRunAndRestoreOnTheGateway()
    {
        string gateway = Path.Combine(KernelRoot, "Control", "Contract", "IFlowExecutionGateway.cs");
        string gatewayText = File.ReadAllText(gateway);

        Assert.Contains("RunAsync", gatewayText, StringComparison.Ordinal);
        Assert.Contains("RunRestoreAsync", gatewayText, StringComparison.Ordinal);
        Assert.Contains("PrepareRestore", gatewayText, StringComparison.Ordinal);
    }
}
