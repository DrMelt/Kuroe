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

/// <summary>重启后的执行表现：同一工作目录装配两次，第二次按记录重建快照，再经执行表现目录按执行器身份取表现段。
/// 命令的退出码与耗时、文件的路径与大小、输入与审批的提问与结果、Llm 的模型与用量与契约端口各自可见。
/// 时钟固定，命令走进程替身，Llm 走替身执行器，文件与等待型节点走真实运行器。</summary>
public sealed class RestartPresentationTests : IDisposable
{
    private const string Output = "1.2.3";
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly ExecutionUsage LlmUsage = new(1, 0, new TokenUsage(10, 5, 15, null, null))
    {
        ContextTokens = 10,
    };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N"));
    private readonly FixedTime _clock = new(Now);

    [Fact(DisplayName = "重启后按记录重建快照，各执行器按身份取到自己的表现段")]
    public void EveryExecutorKeepsItsPresentationAfterARestart()
    {
        TaskId id = Run();
        using TestEnvironment restarted = Assemble();
        TaskSnapshot restored = restarted.Snapshot(id);

        Assert.Equal(TaskState.Done, restored.State);
        Assert.Equal(5, restored.Executions.Count);

        Section(restarted, restored, CommandExecutionReports.Executor, section =>
        {
            Assert.Equal("测试程序", Field(section, "程序"));
            Assert.Equal("0", Field(section, "退出码"));
            Assert.Equal("0秒", Field(section, "耗时"));
            Assert.Equal("否", Field(section, "超时"));
        });

        Section(restarted, restored, FileExecutionReports.WriteExecutor, section =>
        {
            Assert.Equal("{root}/out/result.txt", Field(section, "路径"));
            Assert.Equal(Output.Length.ToString(), Field(section, "字符"));
            Assert.Equal(Output.Length.ToString(), Field(section, "字节"));
        });

        Section(restarted, restored, InputExecutionReports.Executor, section =>
        {
            Assert.Equal("确认目标", Field(section, "提问"));
            Assert.Equal("是", Field(section, "已收到回答"));
            Assert.Equal("3", Field(section, "回答字符"));
        });

        Section(restarted, restored, ApprovalExecutionReports.Executor, section =>
        {
            Assert.Equal("批准继续", Field(section, "提问"));
            Assert.Equal("是", Field(section, "已批准"));
            Assert.Equal("1", Field(section, "产出端口"));
        });

        Section(restarted, restored, LlmExecutionReports.Executor, section =>
        {
            Assert.Equal("fake", Field(section, "模型"));
            Assert.Equal(InfoLabels.Requests(LlmUsage), Field(section, "请求次数"));
            foreach ((string label, string value) in InfoLabels.TokenEntries(LlmUsage))
            {
                Assert.Equal(value, Field(section, label));
            }

            Assert.Equal(InfoLabels.Context(LlmUsage), Field(section, "上下文"));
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
    private TaskId Run()
    {
        using TestEnvironment environment = TestEnvironment.Create(
            ExecutionFlow,
            persistTasks: true,
            process: new FixedProcess(),
            root: _root,
            realRunners: true,
            time: _clock,
            ownsRoot: false);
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

    /// <summary>第二次装配：同一工作目录，流程库为空，任务由存档重建。</summary>
    private TestEnvironment Assemble() => TestEnvironment.Create(
        "{}",
        seedCatalog: false,
        persistTasks: true,
        root: _root,
        realRunners: true,
        time: _clock);

    /// <summary>按执行器身份取该任务里唯一一次执行的表現段并逐项断言。</summary>
    /// <param name="environment">装配好的工作目录。</param>
    /// <param name="task">任务快照。</param>
    /// <param name="executor">执行器身份。</param>
    /// <param name="check">对该执行的表现段的断言。</param>
    private static void Section(
        TestEnvironment environment,
        TaskSnapshot task,
        ExecutorIdentity executor,
        Action<FlowPresentationSection> check)
    {
        NeutralExecutionSnapshot execution = Assert.Single(
            task.Executions,
            candidate => candidate.Request.Executor == executor);
        ErrorOr<FlowPresentationSection> section = environment.Presentations.Section(execution);

        Assert.False(section.IsError, section.FirstError.Description);
        check(section.Value);
    }

    /// <summary>表现段里指定名字的字段取值。</summary>
    /// <param name="section">表现段。</param>
    /// <param name="name">字段名。</param>
    private static string Field(FlowPresentationSection section, string name) =>
        section.Elements
            .OfType<FlowSectionElement.Field>()
            .Single(field => field.Name == name)
            .Value;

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

    /// <summary>固定时刻的时钟替身，不读真实时间。</summary>
    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        /// <inheritdoc/>
        public override DateTimeOffset GetUtcNow() => now;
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

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // 临时目录可能已被清理或占用，收尾不再上报
        }
    }
}