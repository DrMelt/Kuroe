using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Ability.GitLab.Configuration;

namespace Kuroe.Host.Ability.Node.GitLab;

/// <summary>GitLab 节点的描述契约：声明操作、项目、字段与变量；已声明权限时拒绝权限外的操作。</summary>
internal sealed class GitLabNodeTypeDescription(
    IReadOnlyDictionary<string, GitLabPermissionLevel>? permissions = null) : INodeTypeDescription
{
    /// <summary>形状所属的节点类型名。</summary>
    public NodeKind Kind => GitLabNodeTypes.Name;

    /// <summary>GitLab 节点类型的静态形状。</summary>
    public NodeTypeShape Shape => GitLabNodeTypes.Shape;

    /// <summary>参数段声明的字段与取值形态。</summary>
    public IReadOnlyList<ParameterField> Fields { get; } =
    [
        new(GitLabNodeParameterNames.Operation, ParameterValueKind.Text),
        new(GitLabNodeParameterNames.Namespace, ParameterValueKind.Text),
        new(GitLabNodeParameterNames.Project, ParameterValueKind.Text),
        new(GitLabNodeParameterNames.Fields, ParameterValueKind.Map),
        new(GitLabNodeParameterNames.Variables, ParameterValueKind.Map),
    ];

    /// <summary>读出参数段并建出类型实例。</summary>
    public INodeType Read(IParameterReader values, ValidationMessageHandler fail)
    {
        string operationText = values.Text(GitLabNodeParameterNames.Operation) ?? string.Empty;
        if (!GitLabOperationRequests.TryParse(operationText, out GitLabOperation operation))
        {
            fail($"GitLab 节点必须声明合法的 Operation，当前为 {operationText}。");
            operation = GitLabOperation.GetProject;
        }
        else if (!GitLabPermissions.Allows(
            permissions ?? new Dictionary<string, GitLabPermissionLevel>(StringComparer.OrdinalIgnoreCase),
            operation))
        {
            fail($"GitLab 节点声明的操作 {operationText} 不在已授予的 GitLab 权限范围内。");
        }

        string projectNamespace = values.Text(GitLabNodeParameterNames.Namespace) ?? string.Empty;
        string projectName = values.Text(GitLabNodeParameterNames.Project) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(projectNamespace) || string.IsNullOrWhiteSpace(projectName))
        {
            fail("GitLab 节点必须声明 Namespace 与 Project。");
        }
        else if (!GitLabProject.TryCreate(projectNamespace, projectName, out _))
        {
            fail("GitLab 节点的 Namespace 可含多级，Namespace 与 Project 每段只能包含字母、数字、下划线、连字符与点。");
        }

        IReadOnlyDictionary<string, string> fields = values.Mappings(GitLabNodeParameterNames.Fields);
        if (GitLabOperationRequests.ValidateFields(operation, fields, allowPlaceholders: true) is { } invalid)
        {
            fail(invalid.Description);
        }

        return GitLabNodeTypes.Create(new GitLabNodeParameters
        {
            Operation = operation,
            Namespace = projectNamespace,
            Project = projectName,
            Fields = fields,
            Variables = values.Mappings(GitLabNodeParameterNames.Variables),
        });
    }
}

/// <summary>GitLab 节点参数段的字段名。</summary>
internal static class GitLabNodeParameterNames
{
    /// <summary>操作字段。</summary>
    internal const string Operation = "Operation";

    /// <summary>项目命名空间字段。</summary>
    internal const string Namespace = "Namespace";

    /// <summary>项目名字段。</summary>
    internal const string Project = "Project";

    /// <summary>操作字段值。</summary>
    internal const string Fields = "Fields";

    /// <summary>字段变量映射。</summary>
    internal const string Variables = "Variables";
}
