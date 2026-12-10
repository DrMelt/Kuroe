using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Microsoft.Extensions.AI;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests.Tools;

/// <summary>工具面的白名单：按路径给出函数，父路径覆盖子树，模型侧名字不含路径分隔符。</summary>
public sealed class ToolCollectionTests
{
    [Fact(DisplayName = "工具面按白名单过滤")]
    public void Tool_face_filters_to_whitelist()
    {
        ToolCollection tools = new(
        [
            new FakeTool("GetLocalTime"),
            new FakeTool("KuroeInfo/ListTasks", "KuroeInfo/GetTask", "KuroeInfo/GetExecution"),
            new FakeTool("file/read/ReadFile"),
        ],
        new ToolJson());

        IReadOnlyList<AIFunction> built = tools.Build(
            Journal(),
            [new ToolPath("GetLocalTime"), new ToolPath("KuroeInfo"), new ToolPath("file")], TimeProvider.System);

        Assert.Equal(
            ["GetLocalTime", "KuroeInfo_ListTasks", "KuroeInfo_GetTask", "KuroeInfo_GetExecution", "file_read_ReadFile"],
            built.Select(tool => tool.Name));
    }

    [Fact(DisplayName = "白名单父路径授予全部后代")]
    public void Whitelist_parent_path_grants_all_descendants()
    {
        ToolCollection tools = new(
        [
            new FakeTool("GetLocalTime"),
            new FakeTool("KuroeInfo/ListTasks", "KuroeInfo/GetTask", "KuroeInfo/GetExecution"),
        ],
        new ToolJson());

        IReadOnlyList<AIFunction> built = tools.Build(
            Journal(), [new ToolPath("KuroeInfo")], TimeProvider.System);

        Assert.Equal(
            ["KuroeInfo_ListTasks", "KuroeInfo_GetTask", "KuroeInfo_GetExecution"],
            built.Select(tool => tool.Name));
    }

    [Fact(DisplayName = "白名单完整路径只授予该函数")]
    public void Whitelist_full_path_grants_only_that_function()
    {
        ToolCollection tools = new(
        [
            new FakeTool("KuroeInfo/ListTasks", "KuroeInfo/GetTask", "KuroeInfo/GetExecution"),
        ],
        new ToolJson());

        IReadOnlyList<AIFunction> built = tools.Build(
            Journal(), [new ToolPath("KuroeInfo/GetTask")], TimeProvider.System);

        Assert.Equal(["KuroeInfo_GetTask"], built.Select(tool => tool.Name));
    }

    [Fact(DisplayName = "模型接口只接受字母、数字、下划线与连字符，路径含层级时交给模型的名字必须已扁平化")]
    public void Model_facing_names_fit_the_model_interface_character_set()
    {
        ToolCollection tools = new(
        [
            new FakeTool("KuroeInfo/ListTasks", "KuroeInfo/GetTask", "KuroeInfo/GetExecution"),
            new FakeTool("file/read/ReadFile"),
        ],
        new ToolJson());

        IReadOnlyList<AIFunction> built = tools.Build(
            Journal(),
            [new ToolPath("KuroeInfo"), new ToolPath("file")], TimeProvider.System);

        Assert.Equal(
            ["KuroeInfo_ListTasks", "KuroeInfo_GetTask", "KuroeInfo_GetExecution", "file_read_ReadFile"],
            built.Select(tool => tool.Name));
        Assert.All(built, tool => Assert.Matches("^[a-zA-Z0-9_-]+$", tool.Name));
    }

    [Fact(DisplayName = "定义按声明顺序保留完整路径")]
    public void Definitions_keep_full_paths_in_declaration_order()
    {
        ToolCollection tools = new(
            [new FakeTool("GetLocalTime", "KuroeInfo/ListTasks", "file/read/ReadFile")],
            new ToolJson());

        Assert.Equal(
            ["GetLocalTime", "KuroeInfo/ListTasks", "file/read/ReadFile"],
            tools.Definitions.Select(definition => definition.Path.Value));
    }

    [Fact(DisplayName = "相似前缀的白名单不匹配组")]
    public void Whitelist_with_similar_prefix_does_not_match_group()
    {
        ToolCollection tools = new(
        [
            new FakeTool("KuroeInfo/ListTasks", "KuroeInfo/GetTask", "KuroeInfo/GetExecution"),
        ],
        new ToolJson());

        IReadOnlyList<AIFunction> built = tools.Build(
            Journal(), [new ToolPath("KuroeInfoX")], TimeProvider.System);

        Assert.Empty(built);
    }

    [Fact(DisplayName = "工具函数暴露返回 schema")]
    public void Built_functions_expose_the_return_schema()
    {
        ToolCollection tools = new([new FakeTool("GetLocalTime")], new ToolJson());
        AIFunction function = tools.Build(Journal(), [new ToolPath("GetLocalTime")], TimeProvider.System).Single();

        Assert.NotNull(function.ReturnJsonSchema);
        JsonElement schema = function.ReturnJsonSchema.Value;
        Assert.True(schema.TryGetProperty("anyOf", out JsonElement branches));
        Assert.Equal(2, branches.GetArrayLength());
        JsonElement data = branches[0].GetProperty("properties").GetProperty("data");
        Assert.Equal("object", data.GetProperty("type").GetString());
        Assert.True(data.TryGetProperty("properties", out _));
    }

    [Fact(DisplayName = "工具调用只在运行时报告进度")]
    public async Task Tool_invocation_reports_progress_only_while_running()
    {
        ProcessJournal journal = new(TimeProvider.System);
        List<string> progress = [];
        journal.ProgressReported += progress.Add;
        ToolCollection tools = new([new FakeTool("GetLocalTime")], new ToolJson());
        AIFunction function = tools.Build(journal, [new ToolPath("GetLocalTime")], TimeProvider.System).Single();

        await function.InvokeAsync([], TestContext.Current.CancellationToken);

        Assert.Equal(["调用工具 GetLocalTime", string.Empty], progress);
    }

    [Fact(DisplayName = "工具结果以 JSON 给出执行耗时并记录同一耗时")]
    public async Task Tool_result_reports_elapsed_and_records_the_same_elapsed()
    {
        SteppingTimeProvider time = new();
        ProcessJournal journal = new(TimeProvider.System);
        ToolCollection tools = new([new TimedTool(() => time.Advance(820), "结果")], new ToolJson());
        AIFunction function = tools.Build(journal, [new ToolPath("GetLocalTime")], time).Single();

        object? result = await function.InvokeAsync([], TestContext.Current.CancellationToken);

        using JsonDocument document = JsonDocument.Parse(result!.ToString()!);
        Assert.True(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal(0.82, document.RootElement.GetProperty("elapsedSeconds").GetDouble());
        Assert.Equal("结果", document.RootElement.GetProperty("data").GetProperty("text").GetString());
        Assert.Contains("GetLocalTime {}\n执行耗时：0.82 秒", Assert.Single(journal.Entries).Text);
    }

    [Fact(DisplayName = "空工具结果只有空数据与耗时")]
    public async Task An_empty_tool_result_has_empty_data_and_elapsed()
    {
        SteppingTimeProvider time = new();
        ProcessJournal journal = new(TimeProvider.System);
        ToolCollection tools = new([new FakeTool("GetLocalTime")], new ToolJson());
        AIFunction function = tools.Build(journal, [new ToolPath("GetLocalTime")], time).Single();

        object? result = await function.InvokeAsync([], TestContext.Current.CancellationToken);

        using JsonDocument document = JsonDocument.Parse(result!.ToString()!);
        Assert.True(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Empty(document.RootElement.GetProperty("data").EnumerateObject());
        Assert.Contains("GetLocalTime {}\n执行耗时：<0.01 秒", Assert.Single(journal.Entries).Text);
    }

    [Fact(DisplayName = "失败工具调用以 JSON 给出错误与耗时并记录同一耗时")]
    public async Task Failed_tool_call_reports_errors_and_elapsed_and_records_the_same_elapsed()
    {
        SteppingTimeProvider time = new();
        ProcessJournal journal = new(TimeProvider.System);
        ToolCollection tools = new([new FailingTool(() => time.Advance(820))], new ToolJson());
        AIFunction function = tools.Build(journal, [new ToolPath("cmd/Run")], time).Single();

        object? result = await function.InvokeAsync([], TestContext.Current.CancellationToken);

        using JsonDocument document = JsonDocument.Parse(result!.ToString()!);
        Assert.False(document.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal(0.82, document.RootElement.GetProperty("elapsedSeconds").GetDouble());
        Assert.Equal("命令：cmd\n坏了",
            Assert.Single(document.RootElement.GetProperty("errors").EnumerateArray())
                .GetProperty("message").GetString());
        Assert.Contains("cmd/Run {}\n执行耗时：0.82 秒", Assert.Single(journal.Entries).Text);
    }

    [Fact(DisplayName = "异常工具记录耗时后重新抛出")]
    public async Task A_throwing_tool_records_elapsed_before_rethrowing()
    {
        SteppingTimeProvider time = new();
        ProcessJournal journal = new(TimeProvider.System);
        ToolCollection tools = new([new ThrowingTool(() => time.Advance(820))], new ToolJson());
        AIFunction function = tools.Build(journal, [new ToolPath("cmd/Run")], time).Single();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => function.InvokeAsync([], TestContext.Current.CancellationToken).AsTask());

        Assert.Equal(
            "cmd/Run {}\n执行耗时：0.82 秒\nInvalidOperationException: 坏了",
            Assert.Single(journal.Entries).Text);
    }

    private static ProcessJournal Journal() => new(TimeProvider.System);

    private static ToolDefinition EmptyDefinition(string path) =>
        new(new ToolPath(path), "测试工具", ToolInputSchema.Empty)
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

    private sealed class FailingTool(Action? onInvoke = null) : ITool
    {
        public IReadOnlyList<ToolFunction> Functions { get; } =
            [EmptyDefinition("cmd/Run").BindData(() =>
            {
                onInvoke?.Invoke();

                return ToolErrors.Execute("命令：cmd\n坏了");
            })];
    }

    private sealed class TimedTool(Action onInvoke, string result) : ITool
    {
        public IReadOnlyList<ToolFunction> Functions { get; } =
            [new ToolDefinition(new ToolPath("GetLocalTime"), "测试工具", ToolInputSchema.Empty)
            {
                ReturnSchema = ToolReturnSchema.Of(
                    ToolDataSchema.FromJson(JsonSerializer.SerializeToElement(new
                    {
                        type = "object",
                        properties = new { text = new { type = "string" } },
                        required = new[] { "text" },
                        additionalProperties = false,
                    }))),
            }.BindData(() =>
            {
                onInvoke();

                return ToolDataJson.Payload(
                    new TestTextData(result),
                    TestTextJson.Default.TestTextData);
            })];
    }

    private sealed class ThrowingTool(Action onInvoke) : ITool
    {
        public IReadOnlyList<ToolFunction> Functions { get; } =
            [EmptyDefinition("cmd/Run").BindData(() =>
            {
                onInvoke();
                throw new InvalidOperationException("坏了");
            })];
    }

    private sealed class FakeTool(params string[] paths) : ITool
    {
        public IReadOnlyList<ToolFunction> Functions { get; } =
            [
                .. paths.Select(path => EmptyDefinition(path).BindData(() => ToolPayload.Empty)),
            ];
    }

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
internal partial class TestTextJson : JsonSerializerContext;
