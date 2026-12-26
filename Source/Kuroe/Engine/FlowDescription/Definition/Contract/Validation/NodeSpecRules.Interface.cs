using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.FlowDescription.Definition.Contract.Validation;

/// <summary>节点接口的静态规则：输入与输出端口名在同一节点内唯一，端口类型落在类型形状的值域，模式落在端口类型声明的支持范围，
/// 输出按 Value、发布来源与运行期常量判定来源。流程校验与节点库校验共用这一份，报错出口由调用方给出。</summary>
public static partial class NodeSpecRules
{
    /// <summary>逐条检查一个节点的端口声明，每条错误经 <paramref name="fail"/> 报出。<paramref name="shape"/> 给出端口类型值域与推进方式，
    /// 端口模式由端口类型声明支持范围。</summary>
    public static void CheckInterface(
        this NodeSpec node,
        NodeTypeShape? shape,
        ValidationMessageHandler fail)
    {
        bool container = shape?.Organizes ?? node.IsContainer;
        bool organizes = node.IsContainer;
        IReadOnlyList<InputPort> inputs = node.DeclaredInputs;
        foreach (PortName port in Duplicates([.. inputs.Select(port => port.Name)]))
        {
            fail($"输入端口 {port.Value} 重复。");
        }

        CheckForwarding(node, inputs, container, fail);

        if (shape is { } declared)
        {
            foreach (InputPort port in inputs.Where(port => !declared.InputTypes.Contains(port.Type)))
            {
                fail($"输入端口 {port.Name.Value} 的类型只能是 {Types(declared.InputTypes)}。");
            }
        }

        if (container)
        {
            foreach (InputPort port in inputs.Where(port => port.Default is not null))
            {
                fail($"容器输入端口 {port.Name.Value} 不能声明默认值，值由引用处的绑定或 From 提供。");
            }
        }

        foreach (PortName port in Duplicates([.. node.Outputs.Select(port => port.Name)]))
        {
            fail($"输出端口 {port.Value} 重复。");
        }

        foreach (string name in node.Outputs
            .Select(port => port.Name)
            .Where(IsInvalidPortName)
            .Select(name => name.Value))
        {
            fail(string.IsNullOrWhiteSpace(name)
                ? "输出端口名不能为空。"
                : $"输出端口名 {name} 不能含 @。");
        }

        foreach (Port port in node.Outputs.Where(port => !port.Type.Supports(port.Mode)))
        {
            fail($"输出端口 {port.Name.Value} 的类型 {port.Type} 不支持模式 {port.Mode}。");
        }

        if (shape is { } declaredOutput)
        {
            if (declaredOutput.Outputs is OutputDeclaration.Given given && !node.Outputs.SequenceEqual(given.Ports))
            {
                fail("输出端口必须与类型给出的端口一致。");
            }

            IReadOnlyList<PortType> allowed = declaredOutput.AllowedOutputTypes;
            foreach (string port in node.Outputs
                .Where(port => !allowed.Contains(port.Type))
                .Select(port => port.Name.Value))
            {
                fail($"输出端口 {port} 的类型只能是 {Types(allowed)}。");
            }
        }

        foreach (Port port in node.Outputs)
        {
            CheckOutputSource(port, fail);
        }

        CheckPublish(node, organizes, fail);

        NodeEmission emission = node.Spec?.Emission ?? NodeEmission.Repeated;
        bool runtimeConstant = !organizes
            && node.Outputs.Any(port => port.IsConstant && port.Value is null);
        if (runtimeConstant && emission != NodeEmission.Once)
        {
            fail("运行期常量输出需要节点声明 Emission 为 Once。");
        }

        if (emission == NodeEmission.Once)
        {
            if (organizes)
            {
                fail("容器不能声明 Emission。");
            }

            if (!runtimeConstant)
            {
                fail("Emission 为 Once 的节点至少要有一个由执行产出的常量输出。");
            }

            if (node.Outputs.Any(port => !port.IsConstant))
            {
                fail("Emission 为 Once 的节点的输出必须都是常量端口。");
            }

            if (node.From.Count > 0)
            {
                fail("Emission 为 Once 的节点不能声明 From。");
            }
        }

        if (shape is { Organizes: false })
        {
            foreach (InputPort port in inputs.Where(port => port.Default is not null))
            {
                if (port.Type.Semantics != PortSemantics.Text)
                {
                    fail($"输入端口 {port.Name.Value} 的默认值只用于 Text 输入端口。");
                }
                else if (string.IsNullOrWhiteSpace(port.Default))
                {
                    fail($"输入端口 {port.Name.Value} 的默认值不能为空。");
                }
            }
        }

        if (node.Spec is null || shape is { DispatchesExecutions: false })
        {
            return;
        }

        if (node.Outputs.Count(port => port.Type.Semantics == PortSemantics.Context && !port.IsConstant) > 1)
        {
            fail("Context 输出端口至多声明一个。");
        }
    }

    /// <summary>输出端口来源：常量输出只接受固定值，动态输出不接受固定值。输出端口不写 Ref。
    /// 容器的输出来源与发布触发由 <see cref="CheckPublish"/> 校验。</summary>
    private static void CheckOutputSource(Port port, ValidationMessageHandler fail)
    {
        string name = port.Name.Value;
        if (port.IsConstant)
        {
            if (port.Value is { } value && string.IsNullOrWhiteSpace(value))
            {
                fail($"常量输出端口 {name} 的 Value 不能为空。");
            }

            return;
        }

        if (port.Value is not null)
        {
            fail($"动态输出端口 {name} 不能写 Value。");
        }
    }

    /// <summary>容器发布配置：只用于容器；输出来源只接受 成员@端口；非固定值输出必须有来源。</summary>
    private static void CheckPublish(NodeSpec node, bool organizes, ValidationMessageHandler fail)
    {
        NodePublish? publish = node.Publish;
        if (!organizes)
        {
            if (publish is not null)
            {
                fail("执行节点不能声明 Publish，发布配置只属于容器。");
            }

            return;
        }

        if (publish is null)
        {
            foreach (Port port in node.Outputs.Where(port => port.Value is null))
            {
                fail($"容器输出端口 {port.Name.Value} 没有来源，写 Publish.Sources。");
            }

            return;
        }

        if (publish.Trigger is { } trigger && trigger.Source is null)
        {
            fail("Publish.Trigger 只写 成员@端口。");
        }

        foreach ((PortName name, PortRef reference) in publish.Sources)
        {
            if (node.Outputs.Find(name) is not { } output)
            {
                fail($"Publish.Sources 的键 {name.Value} 不是容器输出端口。");
                continue;
            }

            if (output.Value is not null)
            {
                fail($"固定值输出端口 {name.Value} 不能写 Publish.Sources。");
            }

            if (reference.Source is null)
            {
                fail($"Publish.Sources 的输出端口 {name.Value} 只写 成员@端口。");
            }
        }

        foreach (Port port in node.Outputs.Where(port =>
            port.Value is null && !publish.Sources.ContainsKey(port.Name)))
        {
            fail($"容器输出端口 {port.Name.Value} 必须在 Publish.Sources 写来源。");
        }

        if (publish.Trigger is null && publish.Sources.Count == 0)
        {
            fail("Publish 至少要写 Trigger 或 Sources。");
        }
    }

    /// <summary>容器转发表规则：只用于容器，键必须是已声明输入。未写条目按 Constant 转发。</summary>
    private static void CheckForwarding(
        NodeSpec node,
        IReadOnlyList<InputPort> inputs,
        bool container,
        ValidationMessageHandler fail)
    {
        if (!container)
        {
            if (node.Forwarding is { Count: > 0 })
            {
                fail("执行节点不能声明 Forwarding，转发方式只属于容器。");
            }

            return;
        }

        if (node.Forwarding is not { Count: > 0 } forwarding)
        {
            return;
        }

        foreach (PortName name in forwarding.Keys.Where(name => inputs.All(input => input.Name != name)))
        {
            fail($"转发方式 {name.Value} 不是已声明的输入端口。");
        }
    }

    /// <summary>输入是否为容器的 Constant 转发输入。</summary>
    private static bool IsConstantForwarded(NodeSpec node, PortName name)
    {
        if (!node.IsContainer)
        {
            return false;
        }

        if (node.Forwarding is { } forwarding && forwarding.TryGetValue(name, out ForwardMode mode))
        {
            return mode == ForwardMode.Constant;
        }

        return node.Bindings?.ContainsKey(name) == true;
    }

    /// <summary>端口类型值域的展示文本。</summary>
    private static string Types(IReadOnlyList<PortType> types) => types.Count switch
    {
        0 => "（无）",
        1 => types[0].ToString(),
        _ => $"{string.Join("、", types.Take(types.Count - 1).Select(type => type.ToString()))} 或 {types[^1]}",
    };

    /// <summary>端口名不能为空或含 @。</summary>
    private static bool IsInvalidPortName(PortName name) =>
        string.IsNullOrWhiteSpace(name.Value) || name.Value.Contains('@');

    /// <summary>重复出现的端口名。</summary>
    private static IEnumerable<PortName> Duplicates(IReadOnlyList<PortName> names) =>
        names.GroupBy(name => name).Where(group => group.Count() > 1).Select(group => group.Key);
}
