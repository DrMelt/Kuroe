using Kuroe.Presentation.Contract;
using Kuroe.Application.Contract;

namespace Kuroe.Presentation;

/// <summary>流程页的文案与字段：流程库规模、一条流程的一条、流程详情的字段与开始端口，
/// 以及流程详情的节点树。层级只由树段承载，不以缩进表达；流程实现与装配规则不在这一层。</summary>
public static class FlowLines
{
    /// <summary>流程库为空时的一行提示。</summary>
    public const string Empty = "流程库为空，选择「导入流程」导入流程文件。";

    /// <summary>流程库规模的字段：流程条数与实现个数。</summary>
    /// <param name="templates">全部流程模板。</param>
    public static PageField Scale(IReadOnlyList<FlowTemplateView> templates)
    {
        int names = templates.Select(template => template.Name).Distinct(StringComparer.Ordinal).Count();

        return new PageField("流程", $"{names} 条，实现 {templates.Count} 个", Tone.Section);
    }

    /// <summary>流程的展示名：流程名，标注引擎时附上引擎。</summary>
    /// <param name="template">流程模板。</param>
    public static string Label(FlowTemplateView template) =>
        template.Engine is { Length: > 0 } engine ? $"{template.Name} · {engine}" : template.Name;

    /// <summary>开始端口的一行展示文本：自由值、默认值、宿主绑定与常量标记。</summary>
    /// <param name="port">开始端口。</param>
    public static string StartPortLabel(FlowStartPortView port)
    {
        string text = port.Name;
        if (port.Value is { Length: > 0 } value)
        {
            text = $"{port.Name}={value}";
        }
        else if (port.Default is { Length: > 0 } defaultValue)
        {
            text = $"{port.Name}，默认 {defaultValue}";
        }

        if (port.HostInput is { Length: > 0 } input)
        {
            text = $"{text}←{input}";
        }

        return port.Constant ? $"{text}·常量" : text;
    }

    /// <summary>流程详情的字段：流程名、引擎、执行节点数、容器数、说明与开始端口。</summary>
    /// <param name="template">流程模板。</param>
    public static IReadOnlyList<PageField> DetailFields(FlowTemplateView template) =>
    [
        new("流程", template.Name, Tone.Normal),
        new("引擎", Engine(template), Tone.Hint),
        new("执行节点", $"{template.Steps.Count}", Tone.Normal),
        new("容器", $"{template.Groups.Count}", Tone.Normal),
        new("说明", DescriptionText(template), Tone.Hint),
        new("开始端口", StartPorts(template), Tone.Hint),
    ];

    /// <summary>一条流程的一条：流程名、引擎、执行节点与容器数，说明过长时截断并标注。</summary>
    /// <param name="template">流程模板。</param>
    public static PageEntry Entry(FlowTemplateView template) =>
        PageEntry.Plain(
            $"{Label(template)} · 执行节点 {template.Steps.Count} · 容器 {template.Groups.Count}"
            + Description(template),
            Tone.Normal);

    /// <summary>流程详情的节点树：容器按父容器链成层，执行节点挂在其容器之下，不在任何容器下的自成一棵根。</summary>
    /// <param name="template">流程模板。</param>
    public static PageTree Tree(FlowTemplateView template)
    {
        List<Branch> roots = [];
        Dictionary<string, Branch> groups = new(StringComparer.Ordinal);

        foreach (FlowGroupView group in template.Groups)
        {
            Branch branch = new(GroupText(group));
            groups[group.Path] = branch;
            if (group.ParentGroupPath is { Length: > 0 } parent && groups.TryGetValue(parent, out Branch? owner))
            {
                owner.Add(branch);
            }
            else
            {
                roots.Add(branch);
            }
        }

        foreach (FlowStepView step in template.Steps)
        {
            Branch branch = new(StepText(step));
            if (step.GroupPath is { Length: > 0 } owner && groups.TryGetValue(owner, out Branch? group))
            {
                group.Add(branch);
            }
            else
            {
                roots.Add(branch);
            }
        }

        return new PageTree([.. roots.Select(branch => branch.Freeze())]);
    }

    /// <summary>流程说明，没有说明时给占位。</summary>
    private static string DescriptionText(FlowTemplateView template) =>
        template.Description is { Length: > 0 } text ? text : "—";

    /// <summary>流程实现的展示名，未标注时给占位。</summary>
    private static string Engine(FlowTemplateView template) =>
        template.Engine is { Length: > 0 } engine ? engine : "—";

    /// <summary>列表条目里的说明片段，没有说明时为空串。</summary>
    private static string Description(FlowTemplateView template) =>
        template.Description is { Length: > 0 } text
            ? $" · {Truncation.Marked(text, Truncation.QuestionLimit)}"
            : string.Empty;

    /// <summary>开始端口的展示：端口标签以顿号连接，没有端口时给占位。</summary>
    private static string StartPorts(FlowTemplateView template) =>
        template.StartPorts.Count == 0
            ? "—"
            : string.Join('、', template.StartPorts.Select(StartPortLabel));

    /// <summary>容器的一行：标签、类型、输出与上限。</summary>
    private static string GroupText(FlowGroupView group)
    {
        List<string> parts = [group.Label, group.TypeName ?? "容器"];
        if (group.Outputs.Count > 0)
        {
            parts.Add($"输出 {string.Join('、', group.Outputs.Select(port => port.Name))}");
        }

        if (group.MaxExecutions != int.MaxValue)
        {
            parts.Add($"上限 {group.MaxExecutions}");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>执行节点的一行：标签、种类、模型、输入输出、上限与上游。</summary>
    private static string StepText(FlowStepView step)
    {
        List<string> parts = [step.Label, step.Kind];
        if (step.Model is { Length: > 0 } model)
        {
            parts.Add($"模型 {model}");
        }

        IReadOnlyList<FlowPortView> inputs = [.. step.Inputs.Where(port => !port.Static)];
        if (inputs.Count > 0)
        {
            parts.Add($"输入 {string.Join('、', inputs.Select(port => port.Name))}");
        }

        if (step.Outputs.Count > 0)
        {
            parts.Add($"输出 {string.Join('、', step.Outputs.Select(port => port.Name))}");
        }

        if (step.MaxExecutions != FlowStepView.DefaultMaxExecutions && step.MaxExecutions != int.MaxValue)
        {
            parts.Add($"上限 {step.MaxExecutions}");
        }

        if (step.SourceBindings.Count > 0)
        {
            parts.Add($"上游 {string.Join(" 或 ", step.SourceBindings.Select(binding => binding.Text))}");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>构造过程中的节点：文本与子节点，可继续追加子节点。</summary>
    /// <param name="text">节点文本。</param>
    private sealed class Branch(string text)
    {
        private readonly List<Branch> _children = [];

        public void Add(Branch child) => _children.Add(child);

        public PageTreeNode Freeze() => new(text, [.. _children.Select(child => child.Freeze())]);
    }
}

/// <summary>流程导入的结果文案：成功一行结果，逐条说明作为次要信息，条数按流程与节点分别交代。</summary>
public static class FlowResults
{
    /// <summary>导入成功的一行结果。</summary>
    /// <param name="target">安装目标的绝对路径。</param>
    /// <param name="flows">导入的流程数。</param>
    /// <param name="nodes">导入的节点定义数。</param>
    public static string Imported(string target, int flows, int nodes) =>
        $"已安装 {target}，导入 {Summary(flows, nodes)}。";

    /// <summary>导入条数的交代。</summary>
    /// <param name="flows">导入的流程数。</param>
    /// <param name="nodes">导入的节点定义数。</param>
    private static string Summary(int flows, int nodes) => (flows, nodes) switch
    {
        (0, _) => $"{nodes} 个节点定义",
        (_, 0) => $"{flows} 条流程",
        _ => $"{flows} 条流程、{nodes} 个节点定义",
    };
}
