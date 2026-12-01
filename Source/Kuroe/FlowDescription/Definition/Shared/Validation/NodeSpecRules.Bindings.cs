using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.FlowDescription.Definition.Shared.Validation;

/// <summary>输入绑定规则：绑定是常量读取，目标是已声明的非控制输入。容器只有 Constant 转发输入可以绑定。
/// 覆盖要求按引用判定：每个输入要有 Bindings、默认值或 From 来源。</summary>
public static partial class NodeSpecRules
{
    /// <summary>检查绑定目标，逐条经 <paramref name="fail"/> 报出。引用节点在库校验阶段尚未展开，目标由展开后判定。</summary>
    public static void CheckBindings(this NodeSpec node, ValidationMessageHandler fail)
    {
        if (node.Bindings is not { Count: > 0 } bindings)
        {
            return;
        }

        // 引用节点在库校验阶段尚未展开，目标输入与来源端口由流程展开后判定。
        if (node.Use is not null && node.Type is null)
        {
            return;
        }

        foreach (PortName name in bindings.Keys)
        {
            InputPort? target = node.FindInput(name);
            if (target is null)
            {
                fail($"绑定目标 {name.Value} 不是已声明的输入端口。");
                continue;
            }

            if (target.Value.Role == InputRole.Control)
            {
                fail($"绑定目标 {name.Value} 是控制输入，控制输入只能经 From 接线。");
            }

            if (node.IsContainer && !IsConstantForwarded(node, name))
            {
                fail($"容器输入端口 {name.Value} 不是 Constant 转发，不能绑定常量读取。");
            }
        }
    }

    /// <summary>检查每个输入都有来源：绑定、默认值或 From 连接。容器输入不支持默认值。</summary>
    public static void CheckBindingCoverage(
        this NodeSpec node,
        IReadOnlyList<InputPort> inputs,
        bool container,
        ValidationMessageHandler fail)
    {
        if (node.From.Count > 0)
        {
            return;
        }

        foreach (InputPort input in inputs.Where(input => input.Role != InputRole.Control))
        {
            bool bound = node.Bindings?.ContainsKey(input.Name) == true;
            bool linked = node.From.SelectMany(group => group.Links).Any(link => link.Input == input.Name);
            if (bound || linked)
            {
                continue;
            }

            if (!container && input.Default is not null)
            {
                continue;
            }

            fail(input.Role == InputRole.Control
                ? $"控制输入端口 {input.Name.Value} 没有 From 连接。"
                : $"输入端口 {input.Name.Value} 没有来源。");
        }
    }
}