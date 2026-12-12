using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Integration.Tests.Hosting;

/// <summary>内置对话的状态查询工具：结构化数据供模型回答，值来自各服务的只读快照。</summary>
public sealed class KuroeInfoToolTests
{
    [Fact(DisplayName = "任务查询列出并描述已提交任务")]
    public void Task_queries_list_and_describe_the_submitted_task()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        TaskId id = environment.Submit("写一段百字以内的欢迎致辞");

        TaskListKuroeInfoTool listTool = new(environment.TaskReader);
        TaskDetailKuroeInfoTool detailTool = new(environment.TaskReader, TimeProvider.System);
        JsonElement list = Data(listTool.Function);
        JsonElement detail = Data(detailTool.Function, ("taskId", id.Value.ToString()));

        JsonElement task = Assert.Single(list.GetProperty("tasks").EnumerateArray());
        Assert.Equal(id.Short, task.GetProperty("id").GetString());
        Assert.Equal("写一段百字以内的欢迎致辞", task.GetProperty("title").GetString());
        Assert.Equal(id.Short, detail.GetProperty("id").GetString());
        Assert.Equal("写一段百字以内的欢迎致辞", detail.GetProperty("title").GetString());
        Assert.Contains(detail.GetProperty("inputs").EnumerateArray(),
            input => input.GetProperty("port").GetString() == "目标");
    }

    [Fact(DisplayName = "对话任务对任务查询不可见")]
    public async Task Dialogue_task_is_not_visible_to_task_queries()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.Reply = _ => "回复你好";
        ErrorOr<Success> reply = await environment.SayAsync("你好", null);

        TaskListKuroeInfoTool listTool = new(environment.TaskReader);
        TaskDetailKuroeInfoTool detailTool = new(environment.TaskReader, TimeProvider.System);

        Assert.False(reply.IsError, reply.ErrorsText());
        Assert.Empty(Data(listTool.Function).GetProperty("tasks").EnumerateArray());
        Assert.Contains("没有任务", Call(detailTool.Function, ("taskId", "1")));
    }

    [Fact(DisplayName = "执行查询渲染过程与工具条目")]
    public async Task GetExecution_renders_execution_process_and_tool_entry()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.Usage = new Kernel.Execution.Shared.Usage.ExecutionUsage(
            1,
            0,
            new Kernel.Execution.Shared.Usage.TokenUsage(12, 3, 15, null, null))
        {
            ContextTokens = 12,
        };
        environment.Runner.Emits = (_, recordWriter) =>
            recordWriter.AppendToolCall("file/ReadFile", "{}", "完成", false);
        TaskId id = environment.Submit("做一个测试任务");
        await environment.SettleAsync(id);

        ExecutionId executionId = new(environment.Snapshot(id).Executions[0].Id.Value);
        ExecutionDetailKuroeInfoTool tool = new(environment.TaskReader, TimeProvider.System);
        JsonElement data = Data(tool.Function, ("executionId", executionId.Value.ToString()));

        Assert.Equal(executionId.Value, data.GetProperty("executionId").GetInt32());
        JsonElement usage = data.GetProperty("usage");
        Assert.Equal(1, usage.GetProperty("requestCount").GetInt32());
        Assert.Equal(12, usage.GetProperty("contextTokens").GetInt32());
        Assert.Equal(12, usage.GetProperty("inputTokens").GetInt32());
        Assert.Equal(3, usage.GetProperty("outputTokens").GetInt32());
        Assert.Equal(15, usage.GetProperty("totalTokens").GetInt32());
        JsonElement entry = Assert.Single(data.GetProperty("process").GetProperty("entries").EnumerateArray(),
            item => item.GetProperty("label").GetString() == "工具");
        Assert.Equal("工具", entry.GetProperty("label").GetString());
        Assert.Contains("file/ReadFile", entry.GetProperty("text").GetString(), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "执行状态附加进行中的工具调用进度")]
    public void Execution_state_attaches_ongoing_tool_call_progress()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.Gate.HoldAll();
        environment.Runner.Emits = (_, recordWriter) =>
        {
            recordWriter.ReportProgress("调用工具 file/ReadFile");
            recordWriter.AppendToolCall("file/ReadFile", "{}", "完成", false);
        };

        TaskId id = environment.Submit("做一个测试任务");
        TaskSnapshot running = environment.Wait(id, snapshot => snapshot.Executions
            .Any(execution => execution.State == ExecutionState.Running
                && execution.Progress.Contains("调用工具 file/ReadFile", StringComparison.Ordinal)));

        ExecutionId executionId = new(running.Executions
            .First(execution => execution.State == ExecutionState.Running)
            .Id.Value);

        ExecutionDetailKuroeInfoTool executionTool = new(environment.TaskReader, TimeProvider.System);
        TaskDetailKuroeInfoTool taskTool = new(environment.TaskReader, TimeProvider.System);

        Assert.Equal("Running", Data(executionTool.Function, ("executionId", executionId.Value.ToString()))
            .GetProperty("state").GetString());
        Assert.Equal("调用工具 file/ReadFile", Data(executionTool.Function, ("executionId", executionId.Value.ToString()))
            .GetProperty("progress").GetString());
        JsonElement task = Data(taskTool.Function, ("taskId", id.Value.ToString()));
        Assert.Contains(task.GetProperty("executions").EnumerateArray(),
            execution => execution.GetProperty("progress").GetString() == "调用工具 file/ReadFile");

        environment.Runner.Gate.ClearHolds();
    }

    [Fact(DisplayName = "执行状态用输出替换工具进度")]
    public void Execution_state_replaces_tool_progress_with_output()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        environment.Runner.Gate.HoldAll();
        environment.Runner.Emits = (_, recordWriter) =>
        {
            recordWriter.ReportProgress("调用工具 file/ReadFile");
            recordWriter.AppendToolCall("file/ReadFile", "{}", "完成", false);
            recordWriter.AppendContent(LlmRecordFormats.Reply, "回复", "答复");
        };

        TaskId id = environment.Submit("做一个测试任务");
        TaskSnapshot running = environment.Wait(id, snapshot => snapshot.Executions
            .Any(execution => execution.State == ExecutionState.Running
                && execution.Progress == "输出"));

        ExecutionId executionId = new(running.Executions
            .First(execution => execution.State == ExecutionState.Running)
            .Id.Value);

        ExecutionDetailKuroeInfoTool tool = new(environment.TaskReader, TimeProvider.System);
        JsonElement data = Data(tool.Function, ("executionId", executionId.Value.ToString()));

        Assert.Equal("Running", data.GetProperty("state").GetString());
        Assert.Equal("输出", data.GetProperty("progress").GetString());

        environment.Runner.Gate.ClearHolds();
    }

    [Fact(DisplayName = "流程清单列出流程与默认流程")]
    public void ListFlows_lists_flows_and_default()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        FlowListKuroeInfoTool tool = new(environment.Templates);
        string output = Call(tool.Function);

        Assert.Contains("默认", output);
    }

    [Fact(DisplayName = "流程查询描述节点")]
    public void GetFlow_describes_nodes()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        FlowDetailKuroeInfoTool tool = new(environment.Templates);
        JsonElement data = Data(tool.Function, ("flowName", "默认"));
        JsonElement flow = Assert.Single(data.GetProperty("flows").EnumerateArray());

        Assert.Contains(flow.GetProperty("steps").EnumerateArray(),
            step => step.GetProperty("label").GetString() == "制定计划");
        Assert.Contains(flow.GetProperty("steps").EnumerateArray(),
            step => step.GetProperty("model").GetString() == "@MODEL_NAME");
    }

    [Fact(DisplayName = "流程查询显示宿主开始输入表的名称")]
    public void GetFlow_shows_the_host_start_input_from_the_form()
    {
        using TestEnvironment environment = TestEnvironment.Create("""
            {
              "HostStartInputs": { "默认": { "启动路径": "WORKSPACE_PATH" } },
              "Flows": [
                {
                  "Name": "默认",
                  "Ports": [
                      { "Name": "目标", "Type": "Text" },
                      { "Name": "启动路径", "Type": "Text", "Mode": "Constant" },
                      { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
                    ],
                  "Root": {
                    "Name": "实施",
                    "Kind": "Llm",
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME", "启动路径": "@启动路径" },
                    "Inputs": [ { "Name": "目标" }, { "Name": "启动路径", "Type": "Text" } ],
                    "From": [ { "目标": "@目标" } ]
                  }
                }
              ]
            }
            """);

        FlowDetailKuroeInfoTool tool = new(environment.Templates);
        string output = Call(tool.Function, ("flowName", "默认"));

        Assert.Contains("启动路径←WORKSPACE_PATH", output);
    }

    [Fact(DisplayName = "流程查询报告流程不存在")]
    public void GetFlow_reports_missing_flow()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        FlowDetailKuroeInfoTool tool = new(environment.Templates);

        Assert.Contains("没有名为 missing 的流程", Call(tool.Function, ("flowName", "missing")));
    }

    private static string Call(ToolFunction function, params (string Key, object? Value)[] args) =>
        ToolResult.Render(function.Invoke(new ToolCallArguments(args.ToDictionary(pair => pair.Key, pair => pair.Value))));

    private static JsonElement Data(ToolFunction function, params (string Key, object? Value)[] args) =>
        function.Invoke(new ToolCallArguments(args.ToDictionary(pair => pair.Key, pair => pair.Value)))
            .Value.Data;
}
