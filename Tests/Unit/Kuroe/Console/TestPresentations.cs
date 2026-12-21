using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Console.Tests;

/// <summary>执行表现目录替身：按用例固定的执行器身份登记一个提供者，任何执行都给出同一份表现段。
/// 用例只关心页面段与命令，执行器数据由这一份表现段代表。</summary>
internal static class TestPresentations
{
    /// <summary>供页面取用的一份表现段，含一个字段与一行文本。</summary>
    public static FlowPresentationSection SectionOfPage { get; } = new(
        "执行",
        [
            new FlowSectionElement.Field("阶段", "成功"),
            new FlowSectionElement.Text(["样例执行信息。"]),
        ]);

    /// <summary>登记了固定提供者的执行表现目录。</summary>
    public static ExecutionPresentationCatalog Catalog()
    {
        ExecutionPresentationCatalog catalog = new();
        catalog.Register(new StubExecutionPresentationProvider());

        return catalog;
    }

    /// <summary>登记了消息输入呈现提供者的执行表现目录。</summary>
    public static ExecutionPresentationCatalog MessageCatalog()
    {
        ExecutionPresentationCatalog catalog = new();
        catalog.Register(new MessageExecutionPresentationProvider());

        return catalog;
    }

    /// <summary>按执行器身份给出固定表现段的提供者。</summary>
    private sealed class StubExecutionPresentationProvider : IExecutionPresentationProvider
    {
        /// <inheritdoc/>
        public ExecutorIdentity Executor => TaskSnapshots.Executor;

        /// <inheritdoc/>
        public ErrorOr<FlowPresentationSection> Section(ExecutionSnapshot snapshot) => SectionOfPage;

        public ErrorOr<FlowPresentationSection?> Summary(ExecutionSnapshot snapshot) =>
            (FlowPresentationSection?)null;
    }

    /// <summary>按执行器身份给出消息输入呈现方式的提供者。</summary>
    private sealed class MessageExecutionPresentationProvider : IExecutionPresentationProvider
    {
        /// <inheritdoc/>
        public ExecutorIdentity Executor => TaskSnapshots.Executor;

        /// <inheritdoc/>
        public ErrorOr<FlowPresentationSection> Section(ExecutionSnapshot snapshot) =>
            SectionOfPage with { InputPresentation = FlowInputPresentation.Messages };

        public ErrorOr<FlowPresentationSection?> Summary(ExecutionSnapshot snapshot) =>
            (FlowPresentationSection?)null;
    }
}