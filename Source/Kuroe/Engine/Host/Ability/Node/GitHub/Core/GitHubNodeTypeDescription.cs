using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Ability.GitHub.Configuration;

namespace Kuroe.Host.Ability.Node.GitHub;

/// <summary>GitHub 节点的描述契约：声明操作、仓库、安装标识、字段与变量；已声明权限时拒绝权限外的操作。</summary>
internal sealed class GitHubNodeTypeDescription(
    IReadOnlyDictionary<string, GitHubPermissionLevel>? permissions = null) : INodeTypeDescription
{
    /// <summary>形状所属的节点类型名。</summary>
    public NodeKind Kind => GitHubNodeTypes.Name;

    /// <summary>GitHub 节点类型的静态形状。</summary>
    public NodeTypeShape Shape => GitHubNodeTypes.Shape;

    /// <summary>参数段声明的字段与取值形态。</summary>
    public IReadOnlyList<ParameterField> Fields { get; } =
    [
        new(GitHubNodeParameterNames.Operation, ParameterValueKind.Text),
        new(GitHubNodeParameterNames.Owner, ParameterValueKind.Text),
        new(GitHubNodeParameterNames.Repository, ParameterValueKind.Text),
        new(GitHubNodeParameterNames.InstallationId, ParameterValueKind.Number),
        new(GitHubNodeParameterNames.Fields, ParameterValueKind.Map),
        new(GitHubNodeParameterNames.Variables, ParameterValueKind.Map),
    ];

    /// <summary>读出参数段并建出类型实例。</summary>
    public INodeType Read(IParameterReader values, ValidationMessageHandler fail)
    {
        string operationText = values.Text(GitHubNodeParameterNames.Operation) ?? string.Empty;
        if (!GitHubOperationRequests.TryParse(operationText, out GitHubOperation operation))
        {
            fail($"GitHub 节点必须声明合法的 Operation，当前为 {operationText}。");
            operation = GitHubOperation.GetRepository;
        }
        else if (!GitHubPermissions.Allows(
            permissions ?? new Dictionary<string, GitHubPermissionLevel>(StringComparer.OrdinalIgnoreCase),
            operation))
        {
            fail($"GitHub 节点声明的操作 {operationText} 不在已授予的 GitHub App 权限范围内。");
        }

        string owner = values.Text(GitHubNodeParameterNames.Owner) ?? string.Empty;
        string repository = values.Text(GitHubNodeParameterNames.Repository) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repository))
        {
            fail("GitHub 节点必须声明 Owner 与 Repository。");
        }
        else if (!GitHubRepository.TryParse($"{owner}/{repository}", out _))
        {
            fail("GitHub 节点的 Owner 与 Repository 只能包含字母、数字、下划线、连字符与点。");
        }

        long? installation = values.GetInt64(GitHubNodeParameterNames.InstallationId);
        if (installation is <= 0)
        {
            fail("InstallationId 必须是正整数。");
            installation = null;
        }

        IReadOnlyDictionary<string, string> fields = values.Mappings(GitHubNodeParameterNames.Fields);
        if (GitHubOperationRequests.ValidateFields(operation, fields, allowPlaceholders: true) is { } invalid)
        {
            fail(invalid.Description);
        }

        return GitHubNodeTypes.Create(new GitHubNodeParameters
        {
            Operation = operation,
            Owner = owner,
            Repository = repository,
            InstallationId = installation,
            Fields = fields,
            Variables = values.Mappings(GitHubNodeParameterNames.Variables),
        });
    }
}

/// <summary>GitHub 节点参数段的字段名。</summary>
internal static class GitHubNodeParameterNames
{
    /// <summary>操作字段。</summary>
    internal const string Operation = "Operation";

    /// <summary>仓库拥有者字段。</summary>
    internal const string Owner = "Owner";

    /// <summary>仓库名字段。</summary>
    internal const string Repository = "Repository";

    /// <summary>安装标识字段。</summary>
    internal const string InstallationId = "InstallationId";

    /// <summary>操作字段值。</summary>
    internal const string Fields = "Fields";

    /// <summary>字段变量映射。</summary>
    internal const string Variables = "Variables";
}
