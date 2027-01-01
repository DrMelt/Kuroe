using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.Host.Ability.Gitea.Configuration;

namespace Kuroe.Host.Ability.Node.Gitea;

/// <summary>Gitea 节点的描述契约：声明操作、仓库、字段与变量；已声明权限时拒绝权限外的操作。</summary>
internal sealed class GiteaNodeTypeDescription(
    IReadOnlyDictionary<string, GiteaPermissionLevel>? permissions = null) : INodeTypeDescription
{
    /// <summary>形状所属的节点类型名。</summary>
    public NodeKind Kind => GiteaNodeTypes.Name;

    /// <summary>Gitea 节点类型的静态形状。</summary>
    public NodeTypeShape Shape => GiteaNodeTypes.Shape;

    /// <summary>参数段声明的字段与取值形态。</summary>
    public IReadOnlyList<ParameterField> Fields { get; } =
    [
        new(GiteaNodeParameterNames.Operation, ParameterValueKind.Text),
        new(GiteaNodeParameterNames.Owner, ParameterValueKind.Text),
        new(GiteaNodeParameterNames.Repository, ParameterValueKind.Text),
        new(GiteaNodeParameterNames.Fields, ParameterValueKind.Map),
        new(GiteaNodeParameterNames.Variables, ParameterValueKind.Map),
    ];

    /// <summary>读出参数段并建出类型实例。</summary>
    public INodeType Read(IParameterReader values, ValidationMessageHandler fail)
    {
        string operationText = values.Text(GiteaNodeParameterNames.Operation) ?? string.Empty;
        if (!GiteaOperationRequests.TryParse(operationText, out GiteaOperation operation))
        {
            fail($"Gitea 节点必须声明合法的 Operation，当前为 {operationText}。");
            operation = GiteaOperation.GetRepository;
        }
        else if (!GiteaPermissions.Allows(
            permissions ?? new Dictionary<string, GiteaPermissionLevel>(StringComparer.OrdinalIgnoreCase),
            operation))
        {
            fail($"Gitea 节点声明的操作 {operationText} 不在已授予的 Gitea 权限范围内。");
        }

        string owner = values.Text(GiteaNodeParameterNames.Owner) ?? string.Empty;
        string repository = values.Text(GiteaNodeParameterNames.Repository) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repository))
        {
            fail("Gitea 节点必须声明 Owner 与 Repository。");
        }
        else if (!GiteaRepository.TryParse($"{owner}/{repository}", out _))
        {
            fail("Gitea 节点的 Owner 与 Repository 只能包含字母、数字、下划线、连字符与点。");
        }

        IReadOnlyDictionary<string, string> fields = values.Mappings(GiteaNodeParameterNames.Fields);
        if (GiteaOperationRequests.ValidateFields(operation, fields, allowPlaceholders: true) is { } invalid)
        {
            fail(invalid.Description);
        }

        return GiteaNodeTypes.Create(new GiteaNodeParameters
        {
            Operation = operation,
            Owner = owner,
            Repository = repository,
            Fields = fields,
            Variables = values.Mappings(GiteaNodeParameterNames.Variables),
        });
    }
}

/// <summary>Gitea 节点参数段的字段名。</summary>
internal static class GiteaNodeParameterNames
{
    /// <summary>操作字段。</summary>
    internal const string Operation = "Operation";

    /// <summary>仓库拥有者字段。</summary>
    internal const string Owner = "Owner";

    /// <summary>仓库名字段。</summary>
    internal const string Repository = "Repository";

    /// <summary>操作字段值。</summary>
    internal const string Fields = "Fields";

    /// <summary>字段变量映射。</summary>
    internal const string Variables = "Variables";
}
