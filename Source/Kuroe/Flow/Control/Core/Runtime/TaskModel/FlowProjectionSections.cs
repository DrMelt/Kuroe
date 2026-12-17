using System.Globalization;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Flow.Control.Runtime.TaskModel;

/// <summary>图流程的表现段：从步骤与分组读出节点属性、容器发布、实例、端口绑定与恢复标记。
/// 模板视图与运行视图共用这一处装配，两边只在步骤与分组上带各自的当前值。</summary>
internal static class FlowProjectionSections
{
    /// <summary>按步骤与分组装配表现段。没有内容的段不出现，全都没有时为空集合。</summary>
    internal static IReadOnlyList<FlowPresentationSection> Of(
        IReadOnlyList<FlowStepView> steps,
        IReadOnlyList<FlowGroupView> groups)
    {
        List<FlowPresentationSection> sections = [];

        Add(sections, "节点属性", Attributes(steps));
        Add(sections, "端口绑定", Bindings(steps));
        Add(sections, "实例", Instances(steps, groups));
        Add(sections, "容器发布", Publications(groups));
        Add(sections, "恢复标记", Restores(steps));

        return sections;
    }

    private static void Add(List<FlowPresentationSection> sections, string title, List<FlowSectionElement> elements)
    {
        if (elements.Count > 0)
        {
            sections.Add(new FlowPresentationSection(title, elements));
        }
    }

    /// <summary>节点属性：每个步骤的类型、模型与执行器，另加类型给出的属性条目。</summary>
    private static List<FlowSectionElement> Attributes(IReadOnlyList<FlowStepView> steps)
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

        string[] attributes =
        [
            .. steps.SelectMany(step => step.Attributes
                .Select(attribute => $"{step.Path} · {attribute.Name}：{attribute.Value}")),
        ];
        if (attributes.Length > 0)
        {
            elements.Add(new FlowSectionElement.Text(attributes));
        }

        return elements;
    }

    /// <summary>端口绑定：每个步骤的输入端口文本与来源绑定。</summary>
    private static List<FlowSectionElement> Bindings(IReadOnlyList<FlowStepView> steps)
    {
        string[][] rows =
        [
            .. steps.SelectMany(step => step.Inputs
                .Select(port => new[] { step.Path, port.Name, port.Text ?? string.Empty })),
        ];
        string[] sources =
        [
            .. steps.SelectMany(step => step.SourceBindings
                .Select(binding => $"{step.Path} · {binding.Text}")),
        ];

        if (rows.Length == 0 && sources.Length == 0)
        {
            return [];
        }

        return
        [
            .. rows.Length > 0
                ? new FlowSectionElement[] { new FlowSectionElement.Table(["步骤", "输入", "取值"], rows) }
                : [],
            .. sources.Length > 0
                ? new FlowSectionElement[] { new FlowSectionElement.Text(sources) }
                : [],
        ];
    }

    /// <summary>实例：步骤当前进展的实例与分组已建立的实例。</summary>
    private static List<FlowSectionElement> Instances(
        IReadOnlyList<FlowStepView> steps,
        IReadOnlyList<FlowGroupView> groups)
    {
        string[] lines =
        [
            .. steps.Select(step => $"步骤 {step.Path}：{step.Instance}，已启动 {Count(step.ExecutionCount)} 次"),
            .. groups.Select(group => group.Instances.Count == 0
                ? $"容器 {group.Path}：{group.Instance}"
                : $"容器 {group.Path}：{group.Instance}，实例 {string.Join('、', group.Instances)}"),
        ];

        return lines.Length == 0 ? [] : [new FlowSectionElement.Text(lines)];
    }

    /// <summary>容器发布：每个容器的已发布次数与上限。</summary>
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

    /// <summary>恢复标记：每个步骤的当前阻塞与是否可恢复。</summary>
    private static List<FlowSectionElement> Restores(IReadOnlyList<FlowStepView> steps)
    {
        if (steps.Count == 0)
        {
            return [];
        }

        return
        [
            new FlowSectionElement.Table(
                ["步骤", "可恢复", "阻塞原因"],
                [.. steps.Select(step => (IReadOnlyList<string>)[
                    step.Path,
                    step.CanRestore ? "可恢复" : "不可恢复",
                    step.Block ?? "—",
                ])]),
        ];
    }

    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);
}