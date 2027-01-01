using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Host.Ability.Forgejo.Configuration;

namespace Kuroe.Host.Ability.Node.Forgejo;

/// <summary>Forgejo 节点的描述契约：声明操作、仓库、字段与变量；已声明权限时拒绝权限外的操作。</summary>
internal sealed class ForgejoNodeTypeDescription(
    IReadOnlyDictionary<string, ForgejoPermissionLevel>? permissions = null) : INodeTypeDescription
{
    /// <summary>形状所属的节点类型名。</summary>
    public NodeKind Kind => ForgejoNodeTypes.Name;

    /// <summary>Forgejo 节点类型的静态形状。</summary>
    public NodeTypeShape Shape => ForgejoNodeTypes.Shape;

    /// <summary>参数段声明的字段与取值形态。</summary>
    public IReadOnlyList<ParameterField> Fields { get; } =
    [
        new(ForgejoNodeParameterNames.Operation, ParameterValueKind.Text),
        new(ForgejoNodeParameterNames.Owner, ParameterValueKind.Text),
        new(ForgejoNodeParameterNames.Repository, ParameterValueKind.Text),
        new(ForgejoNodeParameterNames.Fields, ParameterValueKind.Map),
        new(ForgejoNodeParameterNames.Variables, ParameterValueKind.Map),
    ];

    /// <summary>读出参数段并建出类型实例。</summary>
    public INodeType Read(IParameterReader values, ValidationMessageHandler fail)
    {
        string operationText = values.Text(ForgejoNodeParameterNames.Operation) ?? string.Empty;
        if (!ForgejoOperationRequests.TryParse(operationText, out ForgejoOperation operation))
        {
            fail($"Forgejo 节点必须声明合法的 Operation，当前为 {operationText}。");
            operation = ForgejoOperation.GetRepository;
        }
        else if (!ForgejoPermissions.Allows(
            permissions ?? new Dictionary<string, ForgejoPermissionLevel>(StringComparer.OrdinalIgnoreCase),
            operation))
        {
            fail($"Forgejo 节点声明的操作 {operationText} 不在已授予的 Forgejo 权限范围内。");
        }

        string owner = values.Text(ForgejoNodeParameterNames.Owner) ?? string.Empty;
        string repository = values.Text(ForgejoNodeParameterNames.Repository) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repository))
        {
            fail("Forgejo 节点必须声明 Owner 与 Repository。");
        }
        else if (!ForgejoRepository.TryParse($"{owner}/{repository}", out _))
        {
            fail("Forgejo 节点的 Owner 与 Repository 只能包含字母、数字、下划线、连字符与点。");
        }

        IReadOnlyDictionary<string, string> fields = values.Mappings(ForgejoNodeParameterNames.Fields);
        if (ForgejoOperationRequests.ValidateFields(operation, fields, allowPlaceholders: true) is { } invalid)
        {
            fail(invalid.Description);
        }

        return ForgejoNodeTypes.Create(new ForgejoNodeParameters
        {
            Operation = operation,
            Owner = owner,
            Repository = repository,
            Fields = fields,
            Variables = values.Mappings(ForgejoNodeParameterNames.Variables),
        });
    }
}

/// <summary>Forgejo 节点参数段的字段名。</summary>
internal static class ForgejoNodeParameterNames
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
