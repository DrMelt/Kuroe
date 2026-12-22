using ErrorOr;
using Kuroe.Host.Ability.Runner.Approval;
using Kuroe.Host.Ability.Runner.Command;
using Kuroe.Host.Ability.Runner.File;
using Kuroe.Host.Ability.Runner.Input;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Host.Composition.Pending;
using Kuroe.Kernel.Execution.Contract.Usage;
using Kuroe.Kernel.TaskModel.Contract;
using Process;
using Xunit;
using NeutralExecutionSnapshot = Kuroe.Kernel.Execution.Contract.State.ExecutionSnapshot;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>重启后的执行报告解码：同一工作目录装配两次，第二次按记录重建快照，再经执行报告解码目录按执行器身份取中性报告数据。
/// 命令的退出码与耗时、文件的路径与大小、输入与审批的提问与结果、Llm 的模型与用量与契约端口各自可见。
/// 时钟固定，命令走进程替身，Llm 走替身执行器，文件与等待型节点走真实运行器。</summary>
public sealed class RestartReportDecodingTests
{
    private const string Output = "1.2.3";
    private static readonly ExecutionUsage LlmUsage = new(1, 0, new TokenUsage(10, 5, 15, null, null))
    {
        ContextTokens = 10,
    };

    private static readonly string Root = FixedTestRoot.Of("integration-restart-presentation");
    private readonly StubTimeProvider _clock = new(TestTime.At);

    [Fact(DisplayName = "重启后按记录重建快照，各执行器按身份取到自己的报告数据")]
    public void EveryExecutorKeepsItsPresentationAfterARestart()
    {
        TaskId id = Run();
        using TestEnvironment restarted = Assemble();
        TaskSnapshot restored = restarted.Snapshot(id);

        Assert.Equal(TaskState.Done, restored.State);
        Assert.Equal(5, restored.Executions.Count);

        Section(restarted, restored, CommandExecutionReports.Executor, section =>
        {
            Assert.Equal("测试程序", Field(section, "program"));
            Assert.Equal("0", Field(section, "exitCode"));
            Assert.Equal("0秒", Field(section, "elapsed"));
            Assert.Equal("否", Field(section, "timedOut"));
        });

        Section(restarted, restored, FileExecutionReports.WriteExecutor, section =>
        {
            Assert.Equal("{root}/out/result.txt", Field(section, "path"));
            Assert.Equal(Output.Length.ToString(), Field(section, "chars"));
            Assert.Equal(Output.Length.ToString(), Field(section, "bytes"));
        });

        Section(restarted, restored, InputExecutionReports.Executor, section =>
        {
            Assert.Equal("确认目标", Field(section, "question"));
            Assert.Equal("是", Field(section, "answered"));
            Assert.Equal("3", Field(section, "answerChars"));
        });

        Section(restarted, restored, ApprovalExecutionReports.Executor, section =>
        {
            Assert.Equal("批准继续", Field(section, "question"));
            Assert.Equal("是", Field(section, "approved"));
            Assert.Equal("1", Field(section, "outputPorts"));
        });

        Section(restarted, restored, LlmExecutionReports.Executor, section =>
        {
            Assert.Equal("fake", Field(section, "model"));
            Assert.Equal("1 次", Field(section, "requests"));
            Assert.Equal("15", Field(section, "tokens"));
            Assert.Equal("10", Field(section, "context"));
        });
    }

    [Fact(DisplayName = "重启后 Llm 用量与契约端口同时取自执行记录")]
    public void TheLlmUsageAndContractPortsComeFromTheRecords()
    {
        TaskId id = Run();
        using TestEnvironment restarted = Assemble();
        NeutralExecutionSnapshot execution = Assert.Single(
            restarted.Snapshot(id).Executions,
            candidate => candidate.Request.Executor == LlmExecutionReports.Executor);

        Assert.Equal(LlmUsage, execution.Usage);
        ExecutionOutput output = execution.Output ?? throw new InvalidOperationException("Llm 执行没有产出。");
        Assert.Contains(output.Values, value => value.Port.Value == "结论" && value.Text == "结论产出");
    }

    [Fact(DisplayName = "重启后执行过程记录随任务存档保留")]
    public void ExecutionRecordsSurviveARestart()
    {
        TaskId id = Run();
        using TestEnvironment restarted = Assemble();
        TaskSnapshot restored = restarted.Snapshot(id);

        Assert.Contains(restored.RecordEntries, entry =>
            entry.Execution is null && entry.Text == "任务完成。");
        NeutralExecutionSnapshot command = Assert.Single(
            restored.Executions,
            execution => execution.Request.Executor == CommandExecutionReports.Executor);
        Assert.Contains(restored.RecordEntries, entry =>
            entry.Execution == command.Id && entry.Text.Contains(Output, StringComparison.Ordinal));
    }

    /// <summary>第一次装配：跑到任务完成并写出存档，随后关停释放租约。</summary>
    private readonly InMemoryWorkspaceFiles _files = new();

    private readonly InMemoryTaskLeaseStores _leases = new();

    private TaskId Run()
    {
        using TestEnvironment environment = TestEnvironment.Create(
            ExecutionFlow,
            persistTasks: true,
            process: new FixedProcess(),
            root: Root,
            files: _files,
            leases: _leases,
            realRunners: true,
            time: _clock);
        environment.Runner.Usage = LlmUsage;
        environment.Runner.ReportFor = ReportFor;

        TaskId id = environment.Submit("重启验证");
        environment.Wait(id, snapshot => environment.Awaiting(id));
        environment.Pendings.Answer(id, null, "已确认").ThrowIfError();
        environment.Wait(id, snapshot => environment.Awaiting(id, PendingKind.Approve).Count > 0);
        environment.Pendings.Approve(id).ThrowIfError();
        Assert.Equal(TaskState.Done, environment.Settle(id).State);
        environment.Tasks.ShutdownAsync().GetAwaiter().GetResult();

        return id;
    }

    /// <summary>第二次装配：同一内存工作区，流程库为空，任务由存档重建。</summary>
    private TestEnvironment Assemble() => TestEnvironment.Create(
        "{}",
        seedCatalog: false,
        persistTasks: true,
        root: Root,
        files: _files,
        leases: _leases,
        realRunners: true,
        time: _clock);

    /// <summary>按执行器身份取该任务里唯一一次执行的表現段并逐项断言。</summary>
    /// <param name="environment">装配好的工作目录。</param>
    /// <param name="task">任务快照。</param>
    /// <param name="executor">执行器身份。</param>
    /// <param name="check">对该执行的报告数据的断言。</param>
    private static void Section(
        TestEnvironment environment,
        TaskSnapshot task,
        ExecutorIdentity executor,
        Action<ExecutionReportData> check)
    {
        NeutralExecutionSnapshot execution = Assert.Single(
            task.Executions,
            candidate => candidate.Request.Executor == executor);
        ErrorOr<ExecutionReportData> section = environment.ReportDecoders.Decode(execution);

        Assert.False(section.IsError, $"{section.FirstError.Code} {section.FirstError.Description}");
        check(section.Value);
    }

    /// <summary>字段的文本展示：与展示层相同的取值拼法，只在这里用于断言解码结果。</summary>
    private static string Field(ExecutionReportData section, string name) =>
        section.Fields.Single(field => field.Key == name).Value switch
        {
            ExecutionReportValue.Text text => text.Value ?? "—",
            ExecutionReportValue.Flag flag => flag.Value ? "是" : "否",
            ExecutionReportValue.Count count => count.Value?.ToString() ?? "—",
            ExecutionReportValue.Elapsed elapsed => elapsed.Value is { } span
                ? (span.TotalMinutes < 1 ? $"{span.TotalSeconds:0}秒" : $"{(int)span.TotalMinutes}分{span.Seconds:00}秒")
                : "—",
            ExecutionReportValue.Context context => context.Value is { } value
                ? value.ToString("N0")
                : "未提供",
            ExecutionReportValue.Requests requests => requests.WithoutUsage switch
            {
                0 => $"{requests.Total} 次",
                var missing when missing == requests.Total => $"{requests.Total} 次（均未返回用量）",
                var missing => $"{requests.Total} 次（{missing} 次未返回用量）",
            },
            ExecutionReportValue.Tokens tokens => tokens.Input is null && tokens.Output is null && tokens.Total is null
                ? "未提供"
                : $"{tokens.Total?.ToString("N0") ?? "—"}",
            ExecutionReportValue.Texts texts => string.Join(' ', texts.Values),
            _ => throw new InvalidOperationException($"未知字段值 {name}。"),
        };

    /// <summary>替身执行器只为 Llm 执行给出报告，其余执行器的报告由各自运行器写出。</summary>
    /// <param name="executor">执行请求上的执行器身份。</param>
    private static ExecutionReport? ReportFor(ExecutorIdentity executor) =>
        executor == LlmExecutionReports.Executor
            ? new ExecutionReport(LlmExecutionReports.Executor, LlmFormat, LlmPayload)
            : null;

    /// <summary>Llm 执行报告的格式名，与本项目声明的格式一致。</summary>
    private const string LlmFormat = "llm.execution.report.v1";

    /// <summary>与固定用量一致的 Llm 执行报告负载。</summary>
    private const string LlmPayload = """
        {
          "phase": "Succeeded",
          "model": "fake",
          "tools": 0,
          "hasSystemPrompt": false,
          "requests": 1,
          "inputTokens": 10,
          "outputTokens": 5,
          "contextTokens": 10,
          "contractPorts": ["结论"],
          "outstandingPorts": [],
          "resumable": false
        }
        """;

    /// <summary>固定输出的进程替身：退出码 0，输出由用例给出。</summary>
    private sealed class FixedProcess : IProcessRunner
    {
        public ProcessResult Run(
            string program,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            TimeSpan timeout) =>
            new(Output, 0, TimedOut: false);
    }

    /// <summary>回答与批准各停一次，随后命令、写入与 Llm 三条执行，共五次执行。</summary>
    private const string ExecutionFlow = """
        {
          "HostStartInputs": { "默认": { "基准": "WORKSPACE_PATH" } },
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                { "Name": "目标", "Type": "Text" },
                { "Name": "基准", "Type": "Text", "Mode": "Constant" },
                { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
              ],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "基准", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                "From": [ { "目标": "@目标" } ],
                "Bindings": { "基准": "@基准", "MODEL_NAME": "@MODEL_NAME" },
                "Nodes": [
                  { "Name": "确认", "Kind": "Input", "Parameters": { "Question": "确认目标" }, "Outputs": [{ "Name": "回答", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "审批", "Kind": "Approval", "Parameters": { "Question": "批准继续" }, "Inputs": [{ "Name": "回答" }], "From": [ { "回答": "确认@回答" } ] },
                  { "Name": "版本", "Kind": "Command", "Parameters": { "Program": "测试程序", "Arguments": [] }, "Inputs": [{ "Name": "触发", "Type": "Signal", "Optional": true }], "From": [ { "触发": "审批@回答" } ] },
                  { "Name": "写出", "Kind": "FileWrite", "Parameters": { "Path": "{root}/out/result.txt", "Variables": { "root": "基准" } }, "Inputs": [{ "Name": "正文" }, { "Name": "基准", "Type": "Text" }], "Bindings": { "基准": "@基准" }, "From": [ { "正文": "版本@Output" } ] },
                  { "Name": "实施", "Kind": "Llm", "Parameters": { "Model": "MODEL_NAME", "PromptInputs": [] }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "正文" }], "From": [ { "正文": "版本@Output" } ] }
                ]
              }
            }
          ]
        }
        """;

}