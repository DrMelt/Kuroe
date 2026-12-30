using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Platform;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Node.Llm;

/// <summary>Llm 节点工具路径与路径变量的装载期规则：映射必须落在白名单内，并覆盖每个可用工具的全部变量。</summary>
internal static class ToolPortRules
{
    /// <summary>按白名单与工具契约校验全部映射，错误经 <paramref name="fail"/> 报出。</summary>
    internal static void Validate(
        LlmParameters? parameters,
        NodeSpec node,
        IToolContractCatalog? contracts,
        NodeScope scope,
        ValidationErrorHandler fail)
    {
        if (parameters is null)
        {
            return;
        }

        void Report(string message) => fail(scope.Node(node.Label.Value, message));

        List<Mapping> mappings = [];
        foreach ((string key, IReadOnlyDictionary<string, string> ports) in parameters.ToolPorts)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                Report("工具路径不能为空。");
                continue;
            }

            if (ToolPath.InvalidReason(key) is { } reason)
            {
                Report($"工具路径 {key} 不合法：{reason}");
                continue;
            }

            foreach ((string variable, string portName) in ports)
            {
                if (PathTemplate.InvalidNameReason(variable, "路径") is { } invalid)
                {
                    Report($"工具 {key} 的路径变量名不合法：{invalid}");
                    continue;
                }

                InputPort? port = node.Inputs.Find(new PortName(portName));
                if (port is null)
                {
                    Report($"工具 {key} 的路径变量 {variable} 映射到未声明的输入端口 {portName}。");
                }
                else if (!PortRules.CarriesText(port.Value.Type))
                {
                    Report($"工具 {key} 的路径变量 {variable} 映射到的输入端口 {portName} 必须是 Text。");
                }
            }

            mappings.Add(new Mapping(new ToolPath(key), ports));
        }

        if (contracts is null)
        {
            return;
        }

        bool Whitelisted(ToolContract contract) =>
            parameters.Tools.Any(tool =>
                tool.Allows(contract.Path)
                || (contract.Subtree && new ToolPath(contract.Path).Allows(tool.Value)));

        IReadOnlyList<ToolContract> all = contracts.Contracts;
        foreach (ToolPath prefix in mappings.Select(mapping => mapping.Prefix))
        {
            List<ToolContract> matched = [.. all.Where(contract => prefix.Allows(contract.Path))];
            if (matched.Count == 0)
            {
                Report($"工具路径 {prefix.Value} 没有匹配任何已注册工具。");
            }
            else if (!matched.Any(Whitelisted))
            {
                Report($"工具路径 {prefix.Value} 不在工具白名单内。");
            }
        }

        foreach (ToolContract contract in all)
        {
            if (!Whitelisted(contract))
            {
                continue;
            }

            List<Mapping> effective = [.. mappings.Where(mapping => mapping.Prefix.Allows(contract.Path))];
            HashSet<string> expected = [.. contract.Variables];
            HashSet<string> optional = [.. contract.OptionalVariables];
            HashSet<string> required = [.. expected.Where(variable => !optional.Contains(variable))];
            if (expected.Count == 0)
            {
                if (effective.Count > 0)
                {
                    Report($"工具 {contract.Path} 没有路径变量，不能写映射。");
                }

                continue;
            }

            if (effective.Count == 0)
            {
                if (required.Count > 0)
                {
                    Report($"工具 {contract.Path} 缺少路径变量 {string.Join('、', required)} 的映射。");
                }

                continue;
            }

            Mapping selected = effective.OrderByDescending(mapping => mapping.Prefix.Value.Length).First();
            HashSet<string> actual = [.. selected.Ports.Keys];
            foreach (string variable in actual.Except(expected))
            {
                Report($"工具 {contract.Path} 的路径变量 {variable} 不属于工具定义。");
            }

            foreach (string variable in required.Except(actual))
            {
                Report($"工具 {contract.Path} 缺少路径变量 {variable} 的映射。");
            }
        }
    }

    private sealed record Mapping(ToolPath Prefix, IReadOnlyDictionary<string, string> Ports);
}