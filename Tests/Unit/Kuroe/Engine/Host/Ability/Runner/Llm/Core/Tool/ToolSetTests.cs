using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Microsoft.Extensions.AI;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests.Tool;

/// <summary>工具面的白名单：按路径给出函数，父路径覆盖子树，模型侧名字不含路径分隔符。</summary>
public sealed class ToolSetTests
{
    [Fact(DisplayName = "工具面按白名单过滤")]
    public void ToolFaceFiltersToWhitelist()
    {
        ToolSet tools = new(
        [
            Function("GetLocalTime"),
            Function("KuroeInfo/ListTasks"), Function("KuroeInfo/GetTask"), Function("KuroeInfo/GetExecution"),
            Function("file/read/ReadFile"),
        ],
        new ToolJson());

        IReadOnlyList<AIFunction> built = tools.Build(
            Record(),
            [new ToolPath("GetLocalTime"), new ToolPath("KuroeInfo"), new ToolPath("file")], TestTime.Clock());

        Assert.Equal(
            ["GetLocalTime", "KuroeInfo_ListTasks", "KuroeInfo_GetTask", "KuroeInfo_GetExecution", "file_read_ReadFile"],
            built.Select(tool => tool.Name));
    }

    [Fact(DisplayName = "白名单父路径授予全部后代")]
    public void WhitelistParentPathGrantsAllDescendants()
    {
        ToolSet tools = new(
        [
            Function("GetLocalTime"),
            Function("KuroeInfo/ListTasks"), Function("KuroeInfo/GetTask"), Function("KuroeInfo/GetExecution"),
        ],
        new ToolJson());

        IReadOnlyList<AIFunction> built = tools.Build(
            Record(), [new ToolPath("KuroeInfo")], TestTime.Clock());

        Assert.Equal(
            ["KuroeInfo_ListTasks", "KuroeInfo_GetTask", "KuroeInfo_GetExecution"],
            built.Select(tool => tool.Name));
    }

    [Fact(DisplayName = "白名单完整路径只授予该函数")]
    public void WhitelistFullPathGrantsOnlyThatFunction()
    {
        ToolSet tools = new(
        [
            Function("KuroeInfo/ListTasks"), Function("KuroeInfo/GetTask"), Function("KuroeInfo/GetExecution"),
        ],
        new ToolJson());

        IReadOnlyList<AIFunction> built = tools.Build(
            Record(), [new ToolPath("KuroeInfo/GetTask")], TestTime.Clock());

        Assert.Equal(["KuroeInfo_GetTask"], built.Select(tool => tool.Name));
    }

    [Fact(DisplayName = "模型接口只接受字母、数字、下划线与连字符，路径含层级时交给模型的名字必须已扁平化")]
    public void ModelFacingNamesFitTheModelInterfaceCharacterSet()
    {
        ToolSet tools = new(
        [
            Function("KuroeInfo/ListTasks"), Function("KuroeInfo/GetTask"), Function("KuroeInfo/GetExecution"),
            Function("file/read/ReadFile"),
        ],
        new ToolJson());

        IReadOnlyList<AIFunction> built = tools.Build(
            Record(),
            [new ToolPath("KuroeInfo"), new ToolPath("file")], TestTime.Clock());

        Assert.Equal(
            ["KuroeInfo_ListTasks", "KuroeInfo_GetTask", "KuroeInfo_GetExecution", "file_read_ReadFile"],
            built.Select(tool => tool.Name));
        Assert.All(built, tool => Assert.Matches("^[a-zA-Z0-9_-]+$", tool.Name));
    }

    [Fact(DisplayName = "定义按声明顺序保留完整路径")]
    public void DefinitionsKeepFullPathsInDeclarationOrder()
    {
        ToolSet tools = new(
            [Function("GetLocalTime"), Function("KuroeInfo/ListTasks"), Function("file/read/ReadFile")],
            new ToolJson());

        Assert.Equal(
            ["GetLocalTime", "KuroeInfo/ListTasks", "file/read/ReadFile"],
            tools.Definitions.Select(definition => definition.Path.Value));
    }

    [Fact(DisplayName = "相似前缀的白名单不匹配组")]
    public void WhitelistWithSimilarPrefixDoesNotMatchGroup()
    {
        ToolSet tools = new(
        [
            Function("KuroeInfo/ListTasks"), Function("KuroeInfo/GetTask"), Function("KuroeInfo/GetExecution"),
        ],
        new ToolJson());

        IReadOnlyList<AIFunction> built = tools.Build(
            Record(), [new ToolPath("KuroeInfoX")], TestTime.Clock());

        Assert.Empty(built);
    }

    [Fact(DisplayName = "工具函数声明暴露返回 schema")]
    public void BuiltFunctionsExposeTheReturnSchema()
    {
        ToolSet tools = new([TimedFunction(() => { }, "结果")], new ToolJson());
        AIFunction function = tools.Build(Record(), [new ToolPath("GetLocalTime")], TestTime.Clock()).Single();

        Assert.NotNull(function.ReturnJsonSchema);
        Assert.True(function.ReturnJsonSchema.Value.TryGetProperty("anyOf", out _));
        JsonElement schema = function.ReturnJsonSchema.Value;
        Assert.True(schema.TryGetProperty("anyOf", out JsonElement branches));
        Assert.Equal(2, branches.GetArrayLength());
        JsonElement data = branches[0].GetProperty("properties").GetProperty("data");
        Assert.Equal("object", data.GetProperty("type").GetString());
        Assert.True(data.TryGetProperty("properties", out _));
    }

    [Fact(DisplayName = "工具调用只在运行时报告进度")]
    public async Task ToolInvocationReportsProgressOnlyWhileRunning()
    {
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        List<string> progress = [];
        recordWriter.ProgressReported += progress.Add;
        ToolSet tools = new([Function("GetLocalTime")], new ToolJson());
        AIFunction function = tools.Build(recordWriter, [new ToolPath("GetLocalTime")], TestTime.Clock()).Single();

        await function.InvokeAsync([], TestContext.Current.CancellationToken);

        Assert.Equal(["调用工具 GetLocalTime", string.Empty], progress);
    }

    [Fact(DisplayName = "工具结果以 JSON 给出执行耗时")]
    public async Task ToolResultReportsElapsed()
    {
        SteppingTimeProvider time = new();
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        ToolSet tools = new([TimedFunction(() => time.Advance(820), "结果")], new ToolJson());
        AIFunction function = tools.Build(recordWriter, [new ToolPath("GetLocalTime")], time).Single();

        object? result = await function.InvokeAsync([], TestContext.Current.CancellationToken);

        using JsonDocument document = JsonDocument.Parse(result!.ToString()!);
        Assert.True(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal(0.82, document.RootElement.GetProperty("elapsedSeconds").GetDouble());
        Assert.Equal("结果", document.RootElement.GetProperty("data").GetProperty("text").GetString());
        Assert.Equal("GetLocalTime {}\n" + result, Assert.Single(recordWriter.Entries).Text);
    }

    [Fact(DisplayName = "空工具结果只有空数据与耗时")]
    public async Task AnEmptyToolResultHasEmptyDataAndElapsed()
    {
        SteppingTimeProvider time = new();
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        ToolSet tools = new([Function("GetLocalTime")], new ToolJson());
        AIFunction function = tools.Build(recordWriter, [new ToolPath("GetLocalTime")], time).Single();

        object? result = await function.InvokeAsync([], TestContext.Current.CancellationToken);

        using JsonDocument document = JsonDocument.Parse(result!.ToString()!);
        Assert.True(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Empty(document.RootElement.GetProperty("data").EnumerateObject());
        Assert.Equal("GetLocalTime {}\n" + result, Assert.Single(recordWriter.Entries).Text);
    }

    [Fact(DisplayName = "失败工具调用以 JSON 给出错误与耗时")]
    public async Task FailedToolCallReportsErrorsAndElapsed()
    {
        SteppingTimeProvider time = new();
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        ToolSet tools = new([FailingFunction(() => time.Advance(820))], new ToolJson());
        AIFunction function = tools.Build(recordWriter, [new ToolPath("cmd/Run")], time).Single();

        object? result = await function.InvokeAsync([], TestContext.Current.CancellationToken);

        using JsonDocument document = JsonDocument.Parse(result!.ToString()!);
        Assert.False(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal(0.82, document.RootElement.GetProperty("elapsedSeconds").GetDouble());
        Assert.Equal("命令：cmd\n坏了",
            Assert.Single(document.RootElement.GetProperty("errors").EnumerateArray())
                .GetProperty("message").GetString());
        Assert.Equal("cmd/Run {}\n" + result, Assert.Single(recordWriter.Entries).Text);
    }

    [Fact(DisplayName = "异常工具给出内部错误结果并记录同一文本")]
    public async Task AThrowingToolReturnsAnInternalErrorResult()
    {
        SteppingTimeProvider time = new();
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        ToolSet tools = new([ThrowingFunction(() => time.Advance(820))], new ToolJson());
        AIFunction function = tools.Build(recordWriter, [new ToolPath("cmd/Run")], time).Single();

        object? result = await function.InvokeAsync([], TestContext.Current.CancellationToken);

        using JsonDocument document = JsonDocument.Parse(result!.ToString()!);
        Assert.False(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal(0.82, document.RootElement.GetProperty("elapsedSeconds").GetDouble());
        JsonElement error = Assert.Single(document.RootElement.GetProperty("errors").EnumerateArray());
        Assert.Equal(ToolErrorCodes.Internal, error.GetProperty("code").GetString());
        Assert.Equal("InvalidOperationException: 坏了", error.GetProperty("message").GetString());
        Assert.Equal("cmd/Run {}\n" + result, Assert.Single(recordWriter.Entries).Text);
    }

    [Fact(DisplayName = "异步工具调用等待完成并记录结果")]
    public async Task AsynchronousToolInvocationAwaitsTheBody()
    {
        TestRecordEntry recordWriter = TestRecordEntry.Create();
        ToolFunction function = ToolFunction.BindAsync(
            EmptyDefinition("mcp/files/read"),
            async (_, _) =>
            {
                await Task.Yield();

                return ToolPayload.Empty;
            });
        ToolSet tools = new([function], new ToolJson());
        AIFunction built = tools.Build(recordWriter, [new ToolPath("mcp")], TestTime.Clock()).Single();

        object? result = await built.InvokeAsync([], TestContext.Current.CancellationToken);

        using JsonDocument document = JsonDocument.Parse(result!.ToString()!);
        Assert.True(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Contains("mcp/files/read", Assert.Single(recordWriter.Entries).Text, StringComparison.Ordinal);
    }

    private static TestRecordEntry Record() => TestRecordEntry.Create();

    private static ToolDefinition EmptyDefinition(string path) =>
        new(new ToolPath(path), "测试工具", ToolInputSchema.Empty)
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

    private static ToolFunction FailingFunction(Action? onInvoke = null) =>
        ToolFunction.Bind(EmptyDefinition("cmd/Run"), () =>
        {
            onInvoke?.Invoke();

            return ToolErrors.Execute("命令：cmd\n坏了");
        });

    private static readonly string[] RequiredProperties = ["text"];

    private static ToolFunction TimedFunction(Action onInvoke, string result) =>
        ToolFunction.Bind(
            new ToolDefinition(new ToolPath("GetLocalTime"), "测试工具", ToolInputSchema.Empty)
            {
                ReturnSchema = ToolReturnSchema.Of(
                    ToolDataSchema.FromJson(JsonSerializer.SerializeToElement(new
                    {
                        type = "object",
                        properties = new { text = new { type = "string" } },
                        required = RequiredProperties,
                        additionalProperties = false,
                    }))),
            },
            () =>
            {
                onInvoke();

                return ToolDataJson.Payload(
                    new TestTextData(result),
                    TestTextJson.Default.TestTextData);
            });

    private static ToolFunction ThrowingFunction(Action onInvoke) =>
        ToolFunction.Bind(EmptyDefinition("cmd/Run"), () =>
        {
            onInvoke();
            throw new InvalidOperationException("坏了");
        });

    private static ToolFunction Function(string path) =>
        ToolFunction.Bind(EmptyDefinition(path), () => ToolPayload.Empty);

    private sealed class SteppingTimeProvider : TimeProvider
    {
        private long _timestamp;

        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => _timestamp;

        public void Advance(long milliseconds) => _timestamp += milliseconds;
    }
}

/// <summary>测试用文本 data。</summary>
internal sealed record TestTextData(string Text) : IToolData;

/// <summary>测试文本 data 的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(TestTextData))]
internal sealed partial class TestTextJson : JsonSerializerContext;
