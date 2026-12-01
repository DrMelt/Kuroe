using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.FlowDescription.Definition.Shared.Validation;

/// <summary><see cref="NodeSpec.From"/> 接线规则：From 是版本读取，目标是已声明且未绑定的输入。容器只有一组 From，
/// 成员通过 @端口 读取的传入来源因此唯一。触发条件只用于控制输入。</summary>
public static partial class NodeSpecRules
{
    /// <summary>检查 <see cref="NodeSpec.From"/> 的目标、覆盖与条件，按节点形态判定需要覆盖的输入。</summary>
    public static void CheckFrom(this NodeSpec node, ValidationMessageHandler fail)
    {
        IReadOnlyList<InputPort> declared = node.DeclaredInputs;
        bool container = node.IsContainer;
        IReadOnlyList<InputPort> unbound = [.. declared.Where(port => node.Bindings?.ContainsKey(port.Name) != true)];
        var required = new HashSet<PortName>([.. unbound
            .Where(port => container || (port.Role != InputRole.Control && port.Default is null))
            .Select(port => port.Name)]);

        if (container && node.From.Count > 1)
        {
            fail("容器只能写一组 From，成员经 @端口 读取的传入来源必须唯一。");
        }

        bool needsFrom = unbound.Any(port =>
            container || (port.Role != InputRole.Control && port.Default is null));
        if (needsFrom && node.From.Count == 0)
        {
            fail(container
                ? "容器声明输入端口时必须给出一组 From。"
                : "输入端口没有绑定与默认值时必须给出一组 From 启动条件。");
        }

        foreach (FromGroup group in node.From)
        {
            var covered = new HashSet<PortName>();
            foreach (FromLink link in group.Links)
            {
                PortName input = link.Input;
                InputPort? declaredInput = node.FindInput(input);
                if (declaredInput is null)
                {
                    fail($"From 连接的目标输入端口 {input} 没有在节点上声明。");
                }
                else if (node.Bindings?.ContainsKey(input) == true)
                {
                    fail($"From 不能连接已由 Bindings 提供值的输入端口 {input}。");
                }
                else if (link.Condition != TriggerCondition.Positive
                    && declaredInput is { Role: not InputRole.Control })
                {
                    fail($"From 连接的目标输入端口 {input} 的触发条件只用于控制输入。");
                }

                if (!covered.Add(input))
                {
                    fail($"From 组内的目标输入端口 {input} 出现多次。");
                }
            }

            foreach (PortName missing in required.Where(port => !covered.Contains(port)))
            {
                fail($"From 组没有覆盖输入端口 {missing.Value}。");
            }
        }
    }
}