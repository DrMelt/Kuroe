using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Ability.GitLab.Configuration;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Node.GitLab.Tests;

/// <summary>GitLab 节点描述与参数读取。</summary>
public sealed class GitLabNodeTypeDescriptionTests
{
    private const string NodeLabel = "同步";

    [Fact(DisplayName = "描述声明种类形状与字段")]
    public void DescriptionDeclaresKindShapeAndFields()
    {
        GitLabNodeTypeDescription description = new();

        Assert.Equal(GitLabNodeTypes.Name, description.Kind);
        Assert.Equal(GitLabNodeTypes.Shape, description.Shape);
        Assert.Equal(
            [
                new ParameterField("Operation", ParameterValueKind.Text),
                new ParameterField("Namespace", ParameterValueKind.Text),
                new ParameterField("Project", ParameterValueKind.Text),
                new ParameterField("Fields", ParameterValueKind.Map),
                new ParameterField("Variables", ParameterValueKind.Map),
            ],
            description.Fields);
    }

    [Fact(DisplayName = "合法参数建出 GitLab 节点类型")]
    public void ValidParametersCreateGitLabNodeType()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        INodeType type = new GitLabNodeTypeDescription().Read(
            new Reader("CreateIssue", "group/sub", "project", new Dictionary<string, string> { ["title"] = "Bug" }),
            failures.Fail);

        GitLabNodeParameters parameters = Assert.IsType<GitLabNodeParameters>(Assert.IsType<GitLabNodeType>(type).Parameters);
        Assert.Empty(failures.Errors);
        Assert.Equal(GitLabOperation.CreateIssue, parameters.Operation);
        Assert.Equal("group/sub", parameters.Namespace);
        Assert.Equal("project", parameters.Project);
        Assert.Equal("Bug", parameters.Fields["title"]);
    }

    [Fact(DisplayName = "缺少必填参数时报告错误")]
    public void MissingRequiredParametersAreReported()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new GitLabNodeTypeDescription().Read(new Reader(), failures.Fail);

        AssertErrorsContain(failures.Errors, ExpectedError.Library(NodeLabel, "GitLab 节点必须声明合法的 Operation，当前为 。"));
    }

    [Fact(DisplayName = "必填操作字段缺失时在描述里报出")]
    public void MissingRequiredFieldIsReported()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new GitLabNodeTypeDescription().Read(
            new Reader("CreateIssue", "group", "project", new Dictionary<string, string> { ["description"] = "x" }),
            failures.Fail);

        AssertErrorsContain(failures.Errors, ExpectedError.Library(NodeLabel, "CreateIssue 缺少 title。"));
    }

    [Fact(DisplayName = "含占位符的字段在描述期不做取值校验")]
    public void PlaceholderFieldSkipsValueValidation()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new GitLabNodeTypeDescription().Read(
            new Reader("CreateMergeRequest", "group", "project", new Dictionary<string, string>
            {
                ["sourceBranch"] = "{源}",
                ["targetBranch"] = "{目标}",
                ["title"] = "合并",
            }),
            failures.Fail);

        Assert.Empty(failures.Errors);
    }

    [Fact(DisplayName = "权限外的操作在描述读取时报出")]
    public void OperationOutsidePermissionsIsReported()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new GitLabNodeTypeDescription(new Dictionary<string, GitLabPermissionLevel>
        {
            ["read_api"] = GitLabPermissionLevel.Read,
        }).Read(
            new Reader("CreateIssue", "group", "project", new Dictionary<string, string> { ["title"] = "x" }),
            failures.Fail);

        AssertErrorsContain(
            failures.Errors,
            ExpectedError.Library(NodeLabel, "GitLab 节点声明的操作 CreateIssue 不在已授予的 GitLab 权限范围内。"));
    }

    [Fact(DisplayName = "操作不支持的字段被报告")]
    public void UnsupportedFieldIsReported()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new GitLabNodeTypeDescription().Read(
            new Reader("GetProject", "group", "project", new Dictionary<string, string> { ["title"] = "x" }),
            failures.Fail);

        AssertErrorsContain(failures.Errors, ExpectedError.Library(NodeLabel, "GitLab 操作 GetProject 不支持字段 title。"));
    }

    private sealed class Reader(
        string? operation = null,
        string? projectNamespace = null,
        string? project = null,
        IReadOnlyDictionary<string, string>? fields = null,
        IReadOnlyDictionary<string, string>? variables = null) : IParameterReader
    {
        public bool Has(string name) => false;

        public string? Text(string name) => name switch
        {
            "Operation" => operation,
            "Namespace" => projectNamespace,
            "Project" => project,
            _ => null,
        };

        public IReadOnlyList<string> Texts(string name) => [];

        public int? GetInt32(string name) => null;

        public long? GetInt64(string name) => null;

        public bool? GetBoolean(string name) => null;

        public IReadOnlyDictionary<string, string> Mappings(string name) => name switch
        {
            "Fields" => fields ?? new Dictionary<string, string>(),
            "Variables" => variables ?? new Dictionary<string, string>(),
            _ => new Dictionary<string, string>(),
        };

        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> MappingMaps(string name) =>
            new Dictionary<string, IReadOnlyDictionary<string, string>>();
    }
}
