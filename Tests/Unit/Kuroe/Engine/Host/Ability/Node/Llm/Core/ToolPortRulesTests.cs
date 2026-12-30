using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Node.Llm.Tests;

/// <summary>工具路径与路径变量的装载期规则：映射落在白名单内并覆盖每个可用工具的全部变量。</summary>
public sealed class ToolPortRulesTests
{
    private const string FlowName = "测试";
    private const string NodeLabel = "干活";

    private static readonly ToolContract Build = new("build/Build", ["root"]);
    private static readonly ToolContract Read = new("file/read/ReadFile", ["root"]);
    private static readonly ToolContract Write = new("file/write/WriteFile", ["project"]);
    private static readonly ToolContract Info = new("KuroeInfo/GetTask", []);
    private static readonly ToolContract McpFiles = new("mcp/files", ["root", "project"])
    {
        Subtree = true,
        OptionalVariables = ["root"],
    };

    private static readonly IToolContractCatalog Catalog = new FakeCatalog(Build, Read, Write, Info, McpFiles);

    [Fact(DisplayName = "前缀映射覆盖每个白名单工具")]
    public void PrefixMappingCoversEveryWhitelistedTool()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("file/read")],
            ToolPorts = Mapping(("file", ("root", "任务路径"))),
        };

        Assert.Empty(Failures(parameters, Text("任务路径")));
    }

    [Fact(DisplayName = "白名单变量工具缺少映射被拒绝")]
    public void MissingMappingForAWhitelistedVariableToolIsRejected()
    {
        LlmParameters parameters = new() { Tools = [new ToolPath("file/read")] };

        AssertErrorsContain(
            Failures(parameters, Text("任务路径")),
            ExpectedError.Node(FlowName, NodeLabel, "工具 file/read/ReadFile 缺少路径变量 root 的映射。"));
    }

    [Fact(DisplayName = "未知变量被拒绝")]
    public void UnknownVariableIsRejected()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("build")],
            ToolPorts = new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["build"] = new Dictionary<string, string>
                {
                    ["root"] = "任务路径",
                    ["extra"] = "任务路径",
                },
            },
        };

        AssertErrorsContain(
            Failures(parameters, Text("任务路径")),
            ExpectedError.Node(FlowName, NodeLabel, "工具 build/Build 的路径变量 extra 不属于工具定义。"));
    }

    [Fact(DisplayName = "缺少变量被拒绝")]
    public void MissingVariableIsRejected()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("build")],
            ToolPorts = new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["build"] = new Dictionary<string, string>(),
            },
        };

        AssertErrorsContain(
            Failures(parameters, Text("任务路径")),
            ExpectedError.Node(FlowName, NodeLabel, "工具 build/Build 缺少路径变量 root 的映射。"));
    }

    [Fact(DisplayName = "未知工具被拒绝")]
    public void UnknownToolIsRejected()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("build")],
            ToolPorts = Mapping(("missing", ("root", "任务路径"))),
        };

        AssertErrorsContain(
            Failures(parameters, Text("任务路径")),
            ExpectedError.Node(FlowName, NodeLabel, "工具路径 missing 没有匹配任何已注册工具。"));
    }

    [Fact(DisplayName = "白名单之外的映射被拒绝")]
    public void MappingOutsideTheWhitelistIsRejected()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("file/read")],
            ToolPorts = Mapping(("file/write", ("project", "项目路径"))),
        };

        AssertErrorsContain(
            Failures(parameters, Text("任务路径"), Text("项目路径")),
            ExpectedError.Node(FlowName, NodeLabel, "工具路径 file/write 不在工具白名单内。"));
    }

    [Fact(DisplayName = "为没有变量的工具做映射被拒绝")]
    public void MappingAToolWithoutVariablesIsRejected()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("KuroeInfo")],
            ToolPorts = Mapping(("KuroeInfo", ("root", "任务路径"))),
        };

        AssertErrorsContain(
            Failures(parameters, Text("任务路径")),
            ExpectedError.Node(FlowName, NodeLabel, "工具 KuroeInfo/GetTask 没有路径变量，不能写映射。"));
    }

    [Fact(DisplayName = "最长前缀优先且具体映射覆盖父项")]
    public void LongestPrefixWinsAndSpecificMappingOverridesTheParent()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("file")],
            ToolPorts = new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["file"] = new Dictionary<string, string> { ["root"] = "任务路径" },
                ["file/write"] = new Dictionary<string, string> { ["project"] = "项目路径" },
            },
        };

        Assert.Empty(Failures(parameters, Text("任务路径"), Text("项目路径")));
    }

    [Fact(DisplayName = "映射端口必须是文本")]
    public void AMappedPortMustBeText()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("build")],
            ToolPorts = Mapping(("build", ("root", "任务路径"))),
        };

        AssertErrorsContain(
            Failures(parameters, new InputPort(new PortName("任务路径"), PortTypes.Signal)),
            ExpectedError.Node(FlowName, NodeLabel, "工具 build 的路径变量 root 映射到的输入端口 任务路径 必须是 Text。"));
    }

    [Fact(DisplayName = "映射端口必须已声明")]
    public void AMappedPortMustBeDeclared()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("build")],
            ToolPorts = Mapping(("build", ("root", "任务路径"))),
        };

        AssertErrorsContain(
            Failures(parameters),
            ExpectedError.Node(FlowName, NodeLabel, "工具 build 的路径变量 root 映射到未声明的输入端口 任务路径。"));
    }

    [Fact(DisplayName = "空映射键被拒绝")]
    public void AnEmptyMappingKeyIsRejected()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("build")],
            ToolPorts = Mapping(("", ("root", "任务路径"))),
        };

        AssertErrorsContain(
            Failures(parameters, Text("任务路径")),
            ExpectedError.Node(FlowName, NodeLabel, "工具路径不能为空。"));
    }

    [Fact(DisplayName = "空变量名被拒绝")]
    public void AnEmptyVariableNameIsRejected()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("build")],
            ToolPorts = Mapping(("build", ("", "任务路径"))),
        };

        AssertErrorsContain(
            Failures(parameters, Text("任务路径")),
            ExpectedError.Node(FlowName, NodeLabel, "工具 build 的路径变量名不合法：路径变量名不能为空。"));
    }

    [Fact(DisplayName = "可省略变量不写映射时使用默认值")]
    public void OptionalVariablesMayBeOmitted()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("mcp/files")],
            ToolPorts = Mapping(("mcp/files", ("project", "项目路径"))),
        };

        Assert.Empty(Failures(parameters, Text("项目路径")));
    }

    [Fact(DisplayName = "必选变量缺少映射仍被拒绝")]
    public void RequiredVariablesAlongsideOptionalOnesAreStillRequired()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("mcp/files")],
            ToolPorts = Mapping(("mcp/files", ("root", "任务路径"))),
        };

        AssertErrorsContain(
            Failures(parameters, Text("任务路径"), Text("项目路径")),
            ExpectedError.Node(FlowName, NodeLabel, "工具 mcp/files 缺少路径变量 project 的映射。"));
    }

    [Fact(DisplayName = "子树契约接受白名单里的完整工具路径")]
    public void SubtreeContractMatchesAFullToolPathInTheWhitelist()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("mcp/files/read")],
            ToolPorts = new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["mcp/files"] = new Dictionary<string, string>
                {
                    ["root"] = "任务路径",
                    ["project"] = "项目路径",
                },
            },
        };

        Assert.Empty(Failures(parameters, Text("任务路径"), Text("项目路径")));
    }

    [Fact(DisplayName = "子树契约的映射必须落在白名单内")]
    public void SubtreeContractMappingOutsideTheWhitelistIsRejected()
    {
        LlmParameters parameters = new()
        {
            Tools = [new ToolPath("mcp/other")],
            ToolPorts = Mapping(("mcp/files", ("root", "任务路径"))),
        };

        AssertErrorsContain(
            Failures(parameters, Text("任务路径"), Text("项目路径")),
            ExpectedError.Node(FlowName, NodeLabel, "工具路径 mcp/files 不在工具白名单内。"));
    }

    private static IReadOnlyList<Error> Failures(
        LlmParameters parameters,
        params InputPort[] inputs)
    {
        LlmNodeType type = new(
            parameters with
            {
                Model = new PortName("MODEL_NAME"),
                PromptInputs = [],
            },
            Catalog);
        NodeSpec node = new()
        {
            Label = new NodeLabel(NodeLabel),
            Type = type,
            Inputs = [new InputPort(new PortName("MODEL_NAME"), PortTypes.Text), .. inputs],
            Outputs = [new Port(new PortName("结论"), PortTypes.Text)],
            Spec = new ExecutableSpec(),
        };

        NodeValidationErrors errors = NodeValidationErrors.Flow(FlowName, NodeLabel);
        type.Validate(node, errors.Scope, errors.Add);

        return errors.Errors;
    }

    private static InputPort Text(string name) => new(new PortName(name), PortTypes.Text);

    private static Dictionary<string, IReadOnlyDictionary<string, string>> Mapping(
        params (string Path, (string Variable, string Port) Port)[] entries) =>
        entries.ToDictionary(
            entry => entry.Path,
            entry => (IReadOnlyDictionary<string, string>)new Dictionary<string, string>
            {
                [entry.Port.Variable] = entry.Port.Port,
            });

    private sealed class FakeCatalog(params ToolContract[] contracts) : IToolContractCatalog
    {
        public IReadOnlyList<ToolContract> Contracts { get; } = contracts;
    }
}
