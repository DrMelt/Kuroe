using System.Globalization;
using Kuroe.Application.Model;

namespace Kuroe.Presentation;

/// <summary>流程表现段的展示装配：从流程视图的属性、步骤与分组读出节点属性、端口绑定、实例、
/// 容器发布、恢复标记；MAF 流程读分组、步骤、发布次数与检查点；对话流程读模型、语言、模式、工具与轮次。
/// 流程实现与本层无关，全部事实由代码接口视图给出。</summary>
public static class FlowSections
{
    /// <summary>按流程模板的种类装配表现段。</summary>
    /// <param name="template">流程模板的事实。</param>
    public static IReadOnlyList<PresentationSection> Of(FlowTemplateView template) =>
        OfCore(
            template.Kind.Length > 0
                ? template.Kind
                : KindOf(template.Implementation.Value),
            template.Steps,
            template.Groups,
            template.Attributes);

    private static string KindOf(string implementation) => implementation switch
    {
        "maf" => "maf",
        "dialogue" => "code",
        _ => "graph",
    };

    private static List<PresentationSection> OfCore(
        string kind,
        IReadOnlyList<FlowStepView> steps,
        IReadOnlyList<FlowGroupView> groups,
        IReadOnlyList<FlowAttributeView> attributes)
    {
        if (kind == "maf")
        {
            return Maf(steps, groups, attributes);
        }

        if (kind == "code")
        {
            return Dialogue(attributes);
        }

        return Graph(steps, groups);
    }

    private static List<PresentationSection> Graph(
        IReadOnlyList<FlowStepView> steps,
        IReadOnlyList<FlowGroupView> groups)
    {
        List<PresentationSection> sections = [];

        Add(sections, "节点属性", Attributes(steps));
        Add(sections, "端口绑定", Bindings(steps));
        Add(sections, "实例", Instances(steps, groups));
        Add(sections, "容器发布", Publications(groups));
        Add(sections, "恢复标记", Restores(steps));

        return sections;
    }

    private static List<PresentationSection> Maf(
        IReadOnlyList<FlowStepView> steps,
        IReadOnlyList<FlowGroupView> groups,
        IReadOnlyList<FlowAttributeView> attributes)
    {
        List<PresentationSection> sections = [];
        FlowAttributeView? checkpoint = attributes.FirstOrDefault(attribute => attribute.Name == "checkpoint");
        FlowAttributeView? session = attributes.FirstOrDefault(attribute => attribute.Name == "session");

        Add(sections, "分组", Grouping(groups));
        Add(sections, "步骤", MafSteps(steps));
        Add(sections, "发布次数", Publications(groups));
        Add(
            sections,
            "检查点",
            checkpoint is not null && session is not null
                ?
                [
                    new PresentationElement.Field("检查点", checkpoint.Value),
                    new PresentationElement.Field("会话", session.Value),
                ]
                : [new PresentationElement.Text(["尚未留下检查点。"]) { Tone = PresentationTone.Hint }]);

        return sections;
    }

    private static List<PresentationSection> Dialogue(IReadOnlyList<FlowAttributeView> attributes)
    {
        List<PresentationSection> sections = [];
        string? model = attributes.FirstOrDefault(attribute => attribute.Name == "model")?.Value;
        string? language = attributes.FirstOrDefault(attribute => attribute.Name == "language")?.Value;
        string? mode = attributes.FirstOrDefault(attribute => attribute.Name == "mode")?.Value;
        string? tools = attributes.FirstOrDefault(attribute => attribute.Name == "tools")?.Value;
        string? rounds = attributes.FirstOrDefault(attribute => attribute.Name == "rounds")?.Value;
        if (model is not null && language is not null && mode is not null && rounds is not null)
        {
            List<PresentationElement> fields =
            [
                new PresentationElement.Field("模型", model),
                new PresentationElement.Field("回复语言", language),
                new PresentationElement.Field("模式", ModeName(mode)),
            ];
            if (tools is not null)
            {
                fields.Add(new PresentationElement.Field("工具", ToolsText(tools)));
            }

            fields.Add(new PresentationElement.Field("轮次", rounds));
            sections.Add(new PresentationSection("对话", fields));
        }

        return sections;
    }

    private static string ToolsText(string tools)
    {
        string[] items = [.. tools.Split(
            ['\n', '\r', ',', '，'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

        return items.Length == 0 ? "无" : string.Join("、", items);
    }

    private static string ModeName(string key) => key switch
    {
        "read" => "只读",
        "edit" => "更改",
        _ => key,
    };

    private static void Add(List<PresentationSection> sections, string title, List<PresentationElement> elements)
    {
        if (elements.Count > 0)
        {
            sections.Add(new PresentationSection(title, elements));
        }
    }

    private static List<PresentationElement> Attributes(IReadOnlyList<FlowStepView> steps)
    {
        if (steps.Count == 0)
        {
            return [];
        }

        List<PresentationElement> elements =
        [
            new PresentationElement.Table(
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
            elements.Add(new PresentationElement.Text(attributes));
        }

        return elements;
    }

    private static List<PresentationElement> Bindings(IReadOnlyList<FlowStepView> steps)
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
                ? new PresentationElement[] { new PresentationElement.Table(["步骤", "输入", "取值"], rows) }
                : [],
            .. sources.Length > 0
                ? new PresentationElement[] { new PresentationElement.Text(sources) }
                : [],
        ];
    }

    private static List<PresentationElement> Instances(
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

        return lines.Length == 0 ? [] : [new PresentationElement.Text(lines)];
    }

    private static List<PresentationElement> Publications(IReadOnlyList<FlowGroupView> groups)
    {
        if (groups.Count == 0)
        {
            return [];
        }

        return
        [
            new PresentationElement.Table(
                ["容器", "已发布", "上限"],
                [.. groups.Select(group => (IReadOnlyList<string>)[
                    group.Path,
                    Count(group.PublicationCount),
                    group.MaxExecutions == int.MaxValue ? "不限" : Count(group.MaxExecutions),
                ])]),
        ];
    }

    private static List<PresentationElement> Restores(IReadOnlyList<FlowStepView> steps)
    {
        if (steps.Count == 0)
        {
            return [];
        }

        return
        [
            new PresentationElement.Table(
                ["步骤", "可恢复", "阻塞原因"],
                [.. steps.Select(step => (IReadOnlyList<string>)[
                    step.Path,
                    step.CanRestore ? "可恢复" : "不可恢复",
                    step.Block ?? "—",
                ])]),
        ];
    }

    private static List<PresentationElement> Grouping(IReadOnlyList<FlowGroupView> groups)
    {
        if (groups.Count == 0)
        {
            return [];
        }

        return
        [
            new PresentationElement.Table(
                ["容器", "成员", "状态"],
                [.. groups.Select(group => (IReadOnlyList<string>)[
                    group.Path,
                    string.Join('、', group.Members),
                    Labels.Of(group.State),
                ])]),
        ];
    }

    private static List<PresentationElement> MafSteps(IReadOnlyList<FlowStepView> steps)
    {
        if (steps.Count == 0)
        {
            return [];
        }

        List<PresentationElement> elements =
        [
            new PresentationElement.Table(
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
            elements.Add(new PresentationElement.Text(bindings));
        }

        return elements;
    }

    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);
}
