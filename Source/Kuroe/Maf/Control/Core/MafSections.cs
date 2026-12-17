using System.Globalization;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Maf.Control;

/// <summary>MAF 流程的表现段：从定义、步骤与分组读出分组、步骤、发布次数与检查点。
/// 模板视图与运行视图共用这一处装配，两边只在步骤状态、发布次数与检查点上带各自的当前值。</summary>
internal static class MafSections
{
    /// <summary>装配表现段。没有内容的段不出现，全都没有时为空集合。</summary>
    internal static IReadOnlyList<FlowPresentationSection> Of(
        IReadOnlyList<FlowStepView> steps,
        IReadOnlyList<FlowGroupView> groups,
        MafWorkflowCheckpoint? checkpoint)
    {
        List<FlowPresentationSection> sections = [];

        Add(sections, "分组", Grouping(groups));
        Add(sections, "步骤", Steps(steps));
        Add(sections, "发布次数", Publications(groups));
        Add(sections, "检查点", Checkpoint(checkpoint));

        return sections;
    }

    private static void Add(List<FlowPresentationSection> sections, string title, List<FlowSectionElement> elements)
    {
        if (elements.Count > 0)
        {
            sections.Add(new FlowPresentationSection(title, elements));
        }
    }

    /// <summary>分组：容器层级、直接成员与状态。</summary>
    private static List<FlowSectionElement> Grouping(IReadOnlyList<FlowGroupView> groups)
    {
        if (groups.Count == 0)
        {
            return [];
        }

        return
        [
            new FlowSectionElement.Table(
                ["容器", "成员", "状态"],
                [.. groups.Select(group => (IReadOnlyList<string>)[
                    group.Path,
                    string.Join('、', group.Members),
                    InfoLabels.Of(group.State),
                ])]),
        ];
    }

    /// <summary>步骤：每个步骤的执行器、模型、输入与来源。</summary>
    private static List<FlowSectionElement> Steps(IReadOnlyList<FlowStepView> steps)
    {
        if (steps.Count == 0)
        {
            return [];
        }

        List<FlowSectionElement> elements =
        [
            new FlowSectionElement.Table(
                ["步骤", "类型", "模型", "执行器"],
                [.. steps.Select(step => (IReadOnlyList<string>)[
                    step.Path,
                    step.Kind,
                    step.Model ?? "—",
                    step.Executor.Value,
                ])]),
        ];

        string[] bindings =
        [
            .. steps.SelectMany(step => step.SourceBindings
                .Select(binding => $"{step.Path} · {binding.Text}")),
        ];
        if (bindings.Length > 0)
        {
            elements.Add(new FlowSectionElement.Text(bindings));
        }

        return elements;
    }

    /// <summary>发布次数：每个容器的已发布次数与上限。</summary>
    private static List<FlowSectionElement> Publications(IReadOnlyList<FlowGroupView> groups)
    {
        if (groups.Count == 0)
        {
            return [];
        }

        return
        [
            new FlowSectionElement.Table(
                ["容器", "已发布", "上限"],
                [.. groups.Select(group => (IReadOnlyList<string>)[
                    group.Path,
                    Count(group.PublicationCount),
                    group.MaxExecutions == int.MaxValue ? "不限" : Count(group.MaxExecutions),
                ])]),
        ];
    }

    /// <summary>检查点：本次运行留下的检查点标识与会话，尚无检查点时给出提示。</summary>
    private static List<FlowSectionElement> Checkpoint(MafWorkflowCheckpoint? checkpoint) =>
        checkpoint is { } current
            ? [new FlowSectionElement.Field("检查点", current.Id), new FlowSectionElement.Field("会话", current.Session)]
            : [new FlowSectionElement.Text(["尚未留下检查点。"]) { Tone = FlowTone.Hint }];

    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);
}