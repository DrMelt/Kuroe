using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.Composition.Tool;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Tool;

/// <summary>执行级工具工厂：按最长工具路径绑定变量，同一工具源的不同工具得到不同映射。</summary>
public sealed class KuroeToolFactoryTests
{
    [Fact(DisplayName = "最长前缀把每个工具绑定到自己的映射")]
    public async Task LongestPrefixBindsEachToolToItsOwnMapping()
    {
        CapturingToolSource source = new(
            new ToolDefinition(new ToolPath("group/tool"), "父", ToolInputSchema.Empty, ["root"])
            {
                ReturnSchema = ToolReturnSchema.Empty,
            },
            new ToolDefinition(new ToolPath("group/sub/tool"), "子", ToolInputSchema.Empty, ["project"])
            {
                ReturnSchema = ToolReturnSchema.Empty,
            });

        LlmExecutionParameters parameters = new(
            null,
            ["group"],
            [],
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["group"] = new Dictionary<string, string> { [PathVariables.RootName] = "任务路径" },
                ["group/sub"] = new Dictionary<string, string> { ["project"] = "项目路径" },
            },
            null);
        ExecutionRequest request = Request(new Dictionary<ExecutionPortName, string>
        {
            [new ExecutionPortName("任务路径")] = "任务值",
            [new ExecutionPortName("项目路径")] = "项目值",
        });

        ToolProvision provision = (await Factory(source)
            .CreateAsync(new Entry(request), parameters, TestContext.Current.CancellationToken)).Value;

        Assert.Equal(["group/tool", "group/sub/tool"],
            provision.Functions.Select(function => function.Definition.Path.Value));
        Assert.Equal("任务值", source.Bindings["group/tool"].Variable("root"));
        Assert.Equal("项目值", source.Bindings["group/sub/tool"].Variable("project"));
    }

    [Fact(DisplayName = "静态端口只读取静态值")]
    public async Task AStaticPortReadsOnlyTheStaticValue()
    {
        CapturingToolSource source = new(new ToolDefinition(new ToolPath("group/tool"), "父", ToolInputSchema.Empty, [PathVariables.RootName])
        {
            ReturnSchema = ToolReturnSchema.Empty,
        });
        ExecutionRequest request = ToolInput(staticPort: true, "任务值", "动态值");
        LlmExecutionParameters parameters = ToolParameters();

        Assert.Single((await Factory(source).CreateAsync(new Entry(request), parameters, TestContext.Current.CancellationToken)).Value.Functions);

        Assert.Equal("任务值", source.Bindings["group/tool"].Variable(PathVariables.RootName));
    }

    [Fact(DisplayName = "动态端口只读取输入值")]
    public async Task ADynamicPortReadsOnlyTheInputValue()
    {
        CapturingToolSource source = new(new ToolDefinition(new ToolPath("group/tool"), "父", ToolInputSchema.Empty, [PathVariables.RootName])
        {
            ReturnSchema = ToolReturnSchema.Empty,
        });
        ExecutionRequest request = ToolInput(staticPort: false, "静态值", "动态值");
        LlmExecutionParameters parameters = ToolParameters();

        Assert.Single((await Factory(source).CreateAsync(new Entry(request), parameters, TestContext.Current.CancellationToken)).Value.Functions);

        Assert.Equal("动态值", source.Bindings["group/tool"].Variable(PathVariables.RootName));
    }

    private static ExecutionRequest ToolInput(bool staticPort, string staticText, string inputText)
    {
        ExecutionPortName port = new("任务路径");

        return Request(new Dictionary<ExecutionPortName, string>
        {
            [port] = staticPort ? staticText : inputText,
        });
    }

    private static LlmExecutionParameters ToolParameters() => new(
        null,
        ["group"],
        [],
        new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["group"] = new Dictionary<string, string> { [PathVariables.RootName] = "任务路径" },
        },
        null);

    private static ExecutionRequest Request(IReadOnlyDictionary<ExecutionPortName, string> texts) =>
        new(
            new ExecutionOwnerId("1"),
            new ExecutionStepId("流程/节点"),
            LlmExecutionReports.Executor,
            [],
            [.. texts.Select(pair => new ExecutionInputValue(pair.Key, pair.Value, null))],
            []);

    [Fact(DisplayName = "宿主附加路径进入工具面且可用定义只含面内工具")]
    public async Task HostAdditionsJoinTheFaceAndAvailableDefinitionsFollowTheFace()
    {
        ToolDefinition one = Definition("group/one");
        ToolDefinition two = Definition("group/two");
        ToolDefinition added = Definition("GetToolSchema");
        RecordingToolSource source = new(one, two, added);
        LlmExecutionParameters parameters = new(
            null,
            ["group/one"],
            [],
            new Dictionary<string, IReadOnlyDictionary<string, string>>(),
            null);
        KuroeToolFactory factory = new(
            new ToolRegistry([source]),
            new ToolFacePolicy([added.Path]),
            KuroePaths.At(FixedTestRoot.Of("kuroe-tool-factory-tests")),
            new InMemoryWorkspaceFiles());

        ToolProvision provision = (await factory.CreateAsync(
            new Entry(Request(new Dictionary<ExecutionPortName, string>())),
            parameters,
            TestContext.Current.CancellationToken)).Value;

        Assert.Equal(
            ["group/one", "ReportCannotComplete", "WithdrawCannotComplete", "GetStatus", "GetToolSchema"],
            provision.Paths.Select(path => path.Value));
        Assert.Equal(
            ["group/one", "GetToolSchema"],
            provision.Functions.Select(function => function.Definition.Path.Value));
        Assert.Equal(
            ["group/one", "GetToolSchema"],
            source.Context!.AvailableDefinitions.Select(definition => definition.Path.Value));
    }

    [Fact(DisplayName = "来源只在可用工具面创建工具")]
    public void ASourceCreatesOnlyToolsInTheAvailableFace()
    {
        ToolDefinition one = new(new ToolPath("group/one"), "一", ToolInputSchema.Empty)
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };
        ToolDefinition two = new(new ToolPath("group/two"), "二", ToolInputSchema.Empty)
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };
        FilteringToolSource source = new(
            ToolEntry.Of(one, () => ToolFunction.Bind(one, () => ToolPayload.Empty)),
            ToolEntry.Of(two, () => ToolFunction.Bind(two, () => ToolPayload.Empty)));
        ToolContext context = new(
            new FixedPortAccess(new ExecutionPortName(PathVariables.RootName), "C:/workspace"),
            new Dictionary<string, IReadOnlyDictionary<string, ExecutionPortName>>(),
            new Entry(Request(new Dictionary<ExecutionPortName, string>())),
            1,
            1,
            [new ToolPath("group/one")]);

        IReadOnlyList<ToolFunction> functions = source.Create(context);

        Assert.Equal("group/one", Assert.Single(functions).Definition.Path.Value);
    }

    private static KuroeToolFactory Factory(IToolSource source) =>
        new(
            new ToolRegistry([source]),
            new ToolFacePolicy([]),
            KuroePaths.At(FixedTestRoot.Of("kuroe-tool-factory-tests")),
            new InMemoryWorkspaceFiles());

    private static ToolDefinition Definition(string path) =>
        new(new ToolPath(path), "测试工具", ToolInputSchema.Empty)
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

    /// <summary>固定返回一个端口文本的访问。</summary>
    private sealed class FixedPortAccess(ExecutionPortName fixedPort, string text) : IExecutionPortAccess
    {
        public IReadOnlyList<ExecutionOutputPort> Outputs => [];

        public string? Text(ExecutionPortName port) => port == fixedPort ? text : null;
    }

    private sealed class Entry(ExecutionRequest request) : IExecutionRequestEntry
    {
        public ExecutionId Id => new(1);

        ExecutionRequest IExecutionRequestEntry.Request => request;

        public ExecutionStatus ReadStatus() => throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> WithdrawCannotComplete() =>
            throw new NotSupportedException();

        public void AppendEntry(
            string label,
            string text,
            ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendRecord(
            string label,
            string text,
            ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendContent(string format, string label, string delta)
        {
        }

        public void ReportProgress(string text)
        {
        }
    }

    private sealed class FilteringToolSource(params ToolEntry[] entries) : ToolSource(entries)
    {
    }

    private sealed class CapturingToolSource(params ToolDefinition[] definitions) : IToolSource
    {
        public IReadOnlyList<ToolDefinition> Definitions { get; } = definitions;

        public Dictionary<string, ToolBinding> Bindings { get; } = [];

        public IReadOnlyList<ToolFunction> Create(ToolContext context) =>
            [
                .. Definitions.Select(definition =>
                {
                    Bindings[definition.Path.Value] = context.For(definition.Path.Value);

                    return ToolFunction.Bind(definition, () => ToolPayload.Empty);
                }),
            ];
    }

    private sealed class RecordingToolSource(params ToolDefinition[] definitions) : IToolSource
    {
        public IReadOnlyList<ToolDefinition> Definitions { get; } = definitions;

        public ToolContext? Context { get; private set; }

        public IReadOnlyList<ToolFunction> Create(ToolContext context)
        {
            Context = context;

            return
            [
                .. Definitions
                    .Where(definition => context.Allows(definition.Path))
                    .Select(definition => ToolFunction.Bind(definition, () => ToolPayload.Empty)),
            ];
        }
    }
}
