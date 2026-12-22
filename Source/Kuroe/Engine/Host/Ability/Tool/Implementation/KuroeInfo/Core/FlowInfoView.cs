using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>流程模板到查询数据的映射。只读取流程模板视图，不产生状态改动。</summary>
internal static class FlowInfoView
{
    /// <summary>一个流程模板的展示对象。</summary>
    public static FlowDetailData Detail(FlowTemplateView flow) =>
        new(
            flow.Name,
            flow.Engine,
            flow.Description,
            [.. flow.StartPorts.Select(Label)],
            [
                .. flow.Groups.Select(group => new FlowGroupData(
                    group.Path,
                    group.Label,
                    group.TypeName,
                    group.ParentGroupPath,
                    PortNames(group.Inputs),
                    PortNames(group.Outputs))),
            ],
            [
                .. flow.Steps.Select(step => new FlowStepData(
                    step.Path,
                    step.Label,
                    step.Kind,
                    step.Model,
                    step.GroupPath,
                    [.. step.Attributes.Select(attribute => new FlowAttributeData(attribute.Name, attribute.Value))],
                    [.. step.SourceBindings.Select(binding => binding.Text)],
                    PortNames(step.Inputs),
                    PortNames(step.Outputs))),
            ]);

    /// <summary>开始端口的一行展示文本。</summary>
    private static string Label(FlowStartPortView port)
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

    /// <summary>端口名数组。</summary>
    private static IReadOnlyList<string> PortNames(IReadOnlyList<FlowPortView> ports) =>
        [.. ports.Select(port => port.Name)];
}