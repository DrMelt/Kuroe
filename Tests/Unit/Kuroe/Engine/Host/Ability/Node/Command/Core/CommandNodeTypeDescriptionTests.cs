using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Node.Command.Tests;

/// <summary>命令节点的描述契约：字段表与参数读取。</summary>
public sealed class CommandNodeTypeDescriptionTests
{
    private const string NodeLabel = "执行";

    private static readonly string Root = FixedTestRoot.Of("command-description-tests");

    [Fact(DisplayName = "描述声明种类形状与字段")]
    public void DescriptionDeclaresTheKindShapeAndFields()
    {
        CommandNodeTypeDescription description = new(Root);

        Assert.Equal(CommandNodeTypes.Name, description.Kind);
        Assert.Equal(CommandNodeTypes.Shape, description.Shape);
        Assert.Equal(
            [
                new ParameterField("Program", ParameterValueKind.Text),
                new ParameterField("Arguments", ParameterValueKind.Texts),
                new ParameterField("WorkingPath", ParameterValueKind.Text),
                new ParameterField("Variables", ParameterValueKind.Map),
                new ParameterField("TimeoutSeconds", ParameterValueKind.Number),
                new ParameterField("MaxChars", ParameterValueKind.Number),
                new ParameterField("FailOnNonZeroExitCode", ParameterValueKind.Boolean),
            ],
            description.Fields);
    }

    [Fact(DisplayName = "读取保留程序实参目录与上限")]
    public void ReadKeepsProgramArgumentsDirectoryAndLimits()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        INodeType type = new CommandNodeTypeDescription(Root)
            .Read(new Reader("dotnet", ["build", "--no-restore"], "{root}/src", 30, 1200,
                new Dictionary<string, string> { ["root"] = "任务路径" }, failOnNonZeroExitCode: true), failures.Fail);

        CommandExecutionParameters parameters =
            Assert.IsType<CommandExecutionParameters>(Assert.IsType<CommandNodeType>(type).Parameters);

        Assert.Empty(failures.Errors);
        Assert.Equal("dotnet", parameters.Program);
        Assert.Equal(["build", "--no-restore"], parameters.Arguments);
        Assert.Equal("{root}/src", parameters.WorkingPath);
        Assert.Equal(new Dictionary<string, string> { ["root"] = "任务路径" }, parameters.Variables);
        Assert.Equal(Root, parameters.RootDirectory);
        Assert.Equal(30, parameters.TimeoutSeconds);
        Assert.Equal(1200, parameters.MaxChars);
        Assert.True(parameters.FailOnNonZeroExitCode);
    }

    [Fact(DisplayName = "缺少程序被报告")]
    public void MissingProgramIsReported()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new CommandNodeTypeDescription(Root).Read(new Reader(), failures.Fail);

        AssertErrors(
            failures.Errors,
            ExpectedError.Library(NodeLabel, "命令执行节点必须声明 Program。"));
    }

    [Fact(DisplayName = "非正超时被报告")]
    public void NonPositiveTimeoutIsReported()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new CommandNodeTypeDescription(Root)
            .Read(new Reader("dotnet", timeoutSeconds: 0), failures.Fail);

        AssertErrors(
            failures.Errors,
            ExpectedError.Library(NodeLabel, "TimeoutSeconds 必须是正整数。"));
    }

    [Fact(DisplayName = "命令节点负数最大字符数被报告")]
    public void NegativeMaxCharsIsReported()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        _ = new CommandNodeTypeDescription(Root)
            .Read(new Reader("dotnet", maxChars: -1), failures.Fail);

        AssertErrors(
            failures.Errors,
            ExpectedError.Library(NodeLabel, "MaxChars 不能是负数。"));
    }

    [Fact(DisplayName = "默认值使用工作区根与声明上限")]
    public void DefaultsUseTheWorkspaceRootAndDeclaredLimits()
    {
        NodeValidationErrors failures = NodeValidationErrors.Library(NodeLabel);
        INodeType type = new CommandNodeTypeDescription(Root)
            .Read(new Reader("dotnet"), failures.Fail);

        CommandExecutionParameters parameters =
            Assert.IsType<CommandExecutionParameters>(Assert.IsType<CommandNodeType>(type).Parameters);

        Assert.Empty(failures.Errors);
        Assert.Null(parameters.WorkingPath);
        Assert.Equal(Root, parameters.RootDirectory);
        Assert.Equal(CommandNodeTypes.DefaultTimeoutSeconds, parameters.TimeoutSeconds);
        Assert.Equal(CommandNodeTypes.DefaultMaxChars, parameters.MaxChars);
        Assert.False(parameters.FailOnNonZeroExitCode);
    }

    [Fact(DisplayName = "注册加入命令节点种类")]
    public void RegistrationAddsTheCommandKind()
    {
        RecordingRegistry registry = new();

        CommandNodeTypeDescriptions.RegisterInto(registry, Root);

        Assert.Equal([CommandNodeTypes.Name], registry.Kinds);
    }

    /// <summary>测试用的参数段取值：只给出命令节点的字段。</summary>
    private sealed class Reader(
        string? program = null,
        IReadOnlyList<string>? arguments = null,
        string? directory = null,
        int? timeoutSeconds = null,
        int? maxChars = null,
        IReadOnlyDictionary<string, string>? variables = null,
        bool? failOnNonZeroExitCode = null) : IParameterReader
    {
        public bool Has(string name) => false;

        public string? Text(string name) => name switch
        {
            "Program" => program,
            "WorkingPath" => directory,
            _ => null,
        };

        public IReadOnlyList<string> Texts(string name) => name == "Arguments" ? arguments ?? [] : [];

        public int? GetInt32(string name) => name switch
        {
            "TimeoutSeconds" => timeoutSeconds,
            "MaxChars" => maxChars,
            _ => null,
        };

        public long? GetInt64(string name) => null;

        public bool? GetBoolean(string name) =>
            name == "FailOnNonZeroExitCode" ? failOnNonZeroExitCode : null;

        public IReadOnlyDictionary<string, string> Mappings(string name) =>
            name == "Variables" ? variables ?? new Dictionary<string, string>() : new Dictionary<string, string>();

        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> MappingMaps(string name) =>
            new Dictionary<string, IReadOnlyDictionary<string, string>>();
    }

    /// <summary>测试用的描述注册表：记录注册序并按名查找。</summary>
    private sealed class RecordingRegistry : INodeTypeDescriptionRegistry
    {
        private readonly List<INodeTypeDescription> _descriptions = [];

        public void Register(INodeTypeDescription description) => _descriptions.Add(description);

        public INodeTypeDescription? Find(NodeKind kind) =>
            _descriptions.FirstOrDefault(description => description.Kind == kind);

        public INodeTypeDescription? Find(string name) =>
            _descriptions.FirstOrDefault(description => description.Kind.Value.Equals(name, StringComparison.OrdinalIgnoreCase));

        public IReadOnlyList<NodeKind> Kinds => [.. _descriptions.Select(description => description.Kind)];
    }
}
