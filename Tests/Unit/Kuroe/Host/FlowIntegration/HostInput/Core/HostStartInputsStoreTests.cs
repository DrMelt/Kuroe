using ErrorOr;
using Kuroe.Host.Platform;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.FlowIntegration.HostInput.Tests;

/// <summary>hostStartInputs.json 的读取：文件不存在或空对象没有表项，结构、名字与值的问题一次给全。</summary>
public sealed class HostStartInputsStoreTests
{
    private readonly string _root = FixedTestRoot.Of("host-start-inputs-store-tests");
    private readonly InMemoryWorkspaceFiles _files = new();

    private string FilePath => Path.Combine(_root, "hostStartInputs.json");

    [Fact(DisplayName = "文件不存在时没有表项")]
    public void AMissingFileHasNoEntries() => Assert.Empty(Load());

    [Fact(DisplayName = "空对象没有表项")]
    public void AnEmptyObjectHasNoEntries() => Assert.Empty(Load("{}"));

    [Fact(DisplayName = "表项按流程名与开始端口名读出")]
    public void EntriesAreReadByFlowAndPort()
    {
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> entries = Load("""
            {
              "HostStartInputs": {
                "默认": { "启动路径": "WORKSPACE_PATH", "模型": "MODEL" }
              }
            }
            """);

        IReadOnlyDictionary<string, string> entry = Assert.Single(entries).Value;
        Assert.Equal("WORKSPACE_PATH", entry["启动路径"]);
        Assert.Equal("MODEL", entry["模型"]);
    }

    [Fact(DisplayName = "表为 null 时没有表项")]
    public void ANullSectionHasNoEntries() => Assert.Empty(Load("""{ "HostStartInputs": null }"""));

    [Fact(DisplayName = "非法 JSON 报错时带上文件路径")]
    public void InvalidJsonReportsTheFile()
    {
        ErrorOr<IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> loaded = TryLoad("{");

        loaded.AssertErrorCode(ErrorCodes.TaskStartInput);
        Assert.Contains("hostStartInputs.json", loaded.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "根节点必须是对象")]
    public void ARootThatIsNotAnObjectIsRejected() =>
        Assert.Contains("JSON 对象", Errors("[]").Single().Description, StringComparison.Ordinal);

    [Fact(DisplayName = "顶层只认 HostStartInputs")]
    public void AnUnknownSectionIsRejected() =>
        Assert.Contains("不认识 Flows", Errors("""{ "Flows": {} }""").Single().Description, StringComparison.Ordinal);

    [Fact(DisplayName = "HostStartInputs 必须是流程名到端口表的映射")]
    public void ASectionThatIsNotAnObjectIsRejected() =>
        Assert.Contains("必须是流程名到端口表的映射",
            Errors("""{ "HostStartInputs": [] }""").Single().Description, StringComparison.Ordinal);

    [Fact(DisplayName = "流程表必须是开始端口到宿主输入名的映射")]
    public void AFlowThatIsNotAnObjectIsRejected() =>
        Assert.Contains("必须是开始端口到宿主输入名的映射",
            Errors("""{ "HostStartInputs": { "默认": [] } }""").Single().Description, StringComparison.Ordinal);

    [Fact(DisplayName = "流程名与端口名不能为空或重复，错误一次给全")]
    public void FlowAndPortNamesMustBePresentAndUnique()
    {
        List<Error> errors = Errors("""
            {
              "HostStartInputs": {
                " ": {},
                "默认": { "": "WORKSPACE_PATH", "启动路径": "MODEL", "启动路径 ": "MODEL" }
              }
            }
            """);

        AssertErrorsAt(
            errors,
            new ExpectedError(
                ErrorCodes.TaskStartInput,
                ErrorLocation.HostInputFile(),
                "输入表里的流程名不能为空。"),
            new ExpectedError(
                ErrorCodes.TaskStartInput,
                ErrorLocation.HostInputFlow("默认"),
                "流程 默认 的输入表里有空的开始端口名。"),
            new ExpectedError(
                ErrorCodes.TaskStartInput,
                ErrorLocation.HostInputPort("默认", "启动路径"),
                "流程 默认 的输入表里端口 启动路径 重复。"));
    }

    [Fact(DisplayName = "宿主输入名必须是非空字符串")]
    public void APortValueMustBeANonBlankString()
    {
        List<Error> errors = Errors("""
            {
              "HostStartInputs": {
                "默认": { "启动": 1, "模型": " " }
              }
            }
            """);

        AssertErrorsAt(
            errors,
            new ExpectedError(
                ErrorCodes.TaskStartInput,
                ErrorLocation.HostInputPort("默认", "启动"),
                "流程 默认 的端口 启动 必须给非空的宿主输入名。"),
            new ExpectedError(
                ErrorCodes.TaskStartInput,
                ErrorLocation.HostInputPort("默认", "模型"),
                "流程 默认 的端口 模型 必须给非空的宿主输入名。"));
    }

    [Fact(DisplayName = "新建表文件写入一条流程表项")]
    public void WriteNewCreatesATableWithOneFlow()
    {
        HostStartInputsStore store = new(FilePath, _files);
        Dictionary<PortName, string> bindings = new()
        {
            [new PortName("任务目录")] = "TASK_WORK_PATH",
            [new PortName("模型")] = "MODEL",
        };

        ErrorOr<Success> written = store.WriteNew(new FlowName("快速开始"), bindings);

        Assert.False(written.IsError);
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> table = store.Load().Value;
        IReadOnlyDictionary<string, string> entry = Assert.Single(table).Value;
        Assert.Equal("TASK_WORK_PATH", entry["任务目录"]);
        Assert.Equal("MODEL", entry["模型"]);

        string json = _files.ReadText(FilePath);
        Assert.Contains("任务目录", json);
        Assert.DoesNotContain("\\u", json);
    }

    [Fact(DisplayName = "表文件已存在时新建写入拒绝且不修改文件")]
    public void WriteNewRefusesAnExistingFile()
    {
        const string existing = """{ "HostStartInputs": { "默认": { "启动路径": "WORKSPACE_PATH" } } }""";
        _files.WriteTextAtomic(FilePath, existing);
        HostStartInputsStore store = new(FilePath, _files);

        ErrorOr<Success> written = store.WriteNew(
            new FlowName("快速开始"),
            new Dictionary<PortName, string> { [new PortName("模型")] = "MODEL" });

        written.AssertErrorCode(ErrorCodes.TaskStartInput);
        Assert.Contains("开始输入表已存在", written.FirstError.Description, StringComparison.Ordinal);
        Assert.Equal(existing, _files.ReadText(FilePath));
    }

    private IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Load(string? json = null)
    {
        if (json is not null)
        {
            _files.WriteTextAtomic(FilePath, json);
        }

        return new HostStartInputsStore(FilePath, _files).Load().Value;
    }

    private ErrorOr<IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> TryLoad(string json)
    {
        _files.WriteTextAtomic(FilePath, json);

        return new HostStartInputsStore(FilePath, _files).Load();
    }

    private List<Error> Errors(string json) => TryLoad(json).ErrorsOrEmptyList;
}