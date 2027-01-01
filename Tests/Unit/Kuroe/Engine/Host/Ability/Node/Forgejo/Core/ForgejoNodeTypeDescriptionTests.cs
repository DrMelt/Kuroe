using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Host.Ability.Forgejo.Configuration;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Node.Forgejo.Tests;

/// <summary>Forgejo 节点描述与参数读取。</summary>
public sealed class ForgejoNodeTypeDescriptionTests
{
    private const string NodeLabel = "同步";

    [Fact(DisplayName = "描述声明种类形状与字段")]
    public void DescriptionDeclaresKindShapeAndFields()
    {
        ForgejoNodeTypeDescription description = new();

        Assert.Equal(ForgejoNodeTypes.Name, description.Kind);
        Assert.Equal(ForgejoNodeTypes.Shape, description.Shape);
        Assert.Equal(
            [
                new ParameterField("Operation", ParameterValueKind.Text),
                new ParameterField("Owner", ParameterValueKind.Text),
                new ParameterField("Repository", ParameterValueKind.Text),
                new ParameterField("Fields", ParameterValueKind.Map),
                new ParameterField("Variables", ParameterValueKind.Map),
            ],
            description.Fields);
    }

    [Fact(DisplayName = "合法参数建出 Forgejo 节点类型")]
    public void ValidParametersCreateForgejoNodeType()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        INodeType type = new ForgejoNodeTypeDescription().Read(
            new Reader("CreateIssue", "acme", "app", new Dictionary<string, string> { ["title"] = "Bug" }),
            failures.Fail);

        ForgejoNodeParameters parameters = Assert.IsType<ForgejoNodeParameters>(Assert.IsType<ForgejoNodeType>(type).Parameters);
        Assert.Empty(failures.Errors);
        Assert.Equal(ForgejoOperation.CreateIssue, parameters.Operation);
        Assert.Equal("acme", parameters.Owner);
        Assert.Equal("app", parameters.Repository);
        Assert.Equal("Bug", parameters.Fields["title"]);
    }

    [Fact(DisplayName = "缺少必填参数时报告错误")]
    public void MissingRequiredParametersAreReported()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new ForgejoNodeTypeDescription().Read(new Reader(), failures.Fail);

        AssertErrorsContain(failures.Errors, ExpectedError.Library(NodeLabel, "Forgejo 节点必须声明合法的 Operation，当前为 。"));
    }

    [Fact(DisplayName = "必填操作字段缺失时在描述里报出")]
    public void MissingRequiredFieldIsReported()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new ForgejoNodeTypeDescription().Read(
            new Reader("CreateIssue", "acme", "app", new Dictionary<string, string> { ["body"] = "x" }),
            failures.Fail);

        AssertErrorsContain(failures.Errors, ExpectedError.Library(NodeLabel, "CreateIssue 缺少 title。"));
    }

    [Fact(DisplayName = "含占位符的字段在描述期不做取值校验")]
    public void PlaceholderFieldSkipsValueValidation()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new ForgejoNodeTypeDescription().Read(
            new Reader("CreatePullRequest", "acme", "app", new Dictionary<string, string>
            {
                ["head"] = "{源}",
                ["base"] = "{目标}",
                ["title"] = "合并",
            }),
            failures.Fail);

        Assert.Empty(failures.Errors);
    }

    [Fact(DisplayName = "权限外的操作在描述读取时报出")]
    public void OperationOutsidePermissionsIsReported()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new ForgejoNodeTypeDescription(new Dictionary<string, ForgejoPermissionLevel>
        {
            ["issue"] = ForgejoPermissionLevel.Read,
        }).Read(
            new Reader("CreateIssue", "acme", "app", new Dictionary<string, string> { ["title"] = "x" }),
            failures.Fail);

        AssertErrorsContain(
            failures.Errors,
            ExpectedError.Library(NodeLabel, "Forgejo 节点声明的操作 CreateIssue 不在已授予的 Forgejo 权限范围内。"));
    }

    [Fact(DisplayName = "操作不支持的字段被报告")]
    public void UnsupportedFieldIsReported()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new ForgejoNodeTypeDescription().Read(
            new Reader("GetRepository", "acme", "app", new Dictionary<string, string> { ["title"] = "x" }),
            failures.Fail);

        AssertErrorsContain(failures.Errors, ExpectedError.Library(NodeLabel, "Forgejo 操作 GetRepository 不支持字段 title。"));
    }

    private sealed class Reader(
        string? operation = null,
        string? owner = null,
        string? repository = null,
        IReadOnlyDictionary<string, string>? fields = null,
        IReadOnlyDictionary<string, string>? variables = null) : IParameterReader
    {
        public bool Has(string name) => false;

        public string? Text(string name) => name switch
        {
            "Operation" => operation,
            "Owner" => owner,
            "Repository" => repository,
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
