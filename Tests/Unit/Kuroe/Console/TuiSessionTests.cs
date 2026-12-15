using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.TaskModel.Persistence.Restoring.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Console.Tests;

/// <summary>会话装配：内存文件访问下按默认选项装配到容器，各失败点停下并给出错误，恢复报告合并后不阻断。</summary>
public sealed class TuiSessionTests
{
    /// <summary>只含等待型节点的流程，用于确认输入节点类型经 Console 的扩展点并入。</summary>
    private const string InputFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }],
                "From": [{ "目标": "@目标" }],
                "Nodes": [
                  {
                    "Name": "确认",
                    "Kind": "Input",
                    "Parameters": { "Question": "确认目标" },
                    "Inputs": [{ "Name": "目标", "Type": "Text" }],
                    "From": [{ "目标": "@目标" }]
                  }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>节点的类型名没有注册，图流程与 MAF 都无法装配它。</summary>
    private const string UnknownKindFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }],
                "From": [{ "目标": "@目标" }],
                "Nodes": [{ "Name": "怪节点", "Kind": "没有这种类型", "From": [{ "目标": "@目标" }] }]
              }
            }
          ]
        }
        """;

    [Fact(DisplayName = "默认选项在内存文件访问上装配成功且没有告警与不可用流程")]
    public async Task DefaultOptionsAssembleIntoAContainer()
    {
        TestWorkspace workspace = TestWorkspace.Create(InputFlow);

        TuiStartup startup = workspace.Assemble();

        TuiStartup.Started started = Assert.IsType<TuiStartup.Started>(startup);
        Assert.Empty(started.Warnings);
        await using ITuiSession session = started.Session;
        Assert.Empty(session.Restore().Failures);
        Assert.NotNull(session.Content);
        Assert.NotNull(session.Delivery);
    }

    [Fact(DisplayName = "默认工作目录没有任何流程文件时装配成功")]
    public async Task EmptyFlowLibraryAssembles()
    {
        TestWorkspace workspace = TestWorkspace.Create(null);

        TuiStartup.Started started = Assert.IsType<TuiStartup.Started>(workspace.Assemble());
        await using ITuiSession session = started.Session;
        Assert.Empty(started.Warnings);
        Assert.Empty(session.Restore().Failures);
    }

    [Fact(DisplayName = "核心装配失败给出启动错误")]
    public void CoreAssemblyFailureIsReported()
    {
        TestWorkspace workspace = TestWorkspace.Create(null);
        workspace.Files.AddFile(Path.Combine(workspace.Paths.ConfigDirectory, "settings.json"), "{ 不是 JSON");

        TuiStartup.Rejected rejected = Assert.IsType<TuiStartup.Rejected>(workspace.Assemble());

        Assert.NotEmpty(rejected.Errors);
    }

    [Fact(DisplayName = "流程实现装配失败给出启动错误")]
    public void FlowIntegrationFailureIsReported()
    {
        TestWorkspace workspace = TestWorkspace.Create(null);
        workspace.Files.AddFile(Path.Combine(workspace.Paths.ConfigDirectory, "hostStartInputs.json"), "[1, 2]");

        TuiStartup.Rejected rejected = Assert.IsType<TuiStartup.Rejected>(workspace.Assemble());

        Assert.NotEmpty(rejected.Errors);
    }

    [Fact(DisplayName = "流程不可用即拒绝启动，不装配助手")]
    public void UnavailableFlowRejectsStartup()
    {
        TestWorkspace workspace = TestWorkspace.Create(UnknownKindFlow);

        TuiStartup.Rejected rejected = Assert.IsType<TuiStartup.Rejected>(workspace.Assemble());

        Assert.NotEmpty(rejected.Errors);
        Assert.Contains(rejected.Errors, error => error.Code == FlowErrorCodes.FlowAssembly);
    }

    [Fact(DisplayName = "助手装配失败给出启动错误")]
    public void AssistantAssemblyFailureIsReported()
    {
        TestWorkspace workspace = TestWorkspace.Create(InputFlow);
        workspace.Files.AddFile(
            Path.Combine(workspace.Paths.ConfigDirectory, "tools.json"),
            """
            {
              "Tools": [
                {
                  "Name": "ListSourceDirectory",
                  "Group": "source",
                  "Template": ["echo"]
                }
              ]
            }
            """);

        TuiStartup.Rejected rejected = Assert.IsType<TuiStartup.Rejected>(workspace.Assemble());

        Assert.NotEmpty(rejected.Errors);
    }

    [Fact(DisplayName = "任务与对话两份恢复报告合并后逐条给出")]
    public void RestoreMergesTaskAndDialogueReports()
    {
        TestWorkspace workspace = TestWorkspace.Create(null);
        workspace.Files.AddFile(
            Path.Combine(workspace.Paths.RecordsDirectory, "坏存档.json"),
            "{ 不是存档");
        workspace.Files.AddFile(
            Path.Combine(workspace.Paths.AssistantRecordsDirectory, "坏存档.json"),
            "{ 不是存档");

        TuiStartup.Started started = Assert.IsType<TuiStartup.Started>(workspace.Assemble());
        TaskLoadReport report = started.Session.Restore();

        Assert.Equal(2, report.Failures.Count);
    }

    [Fact(DisplayName = "释放时按任务关停、对话关闭、容器释放的顺序收口")]
    public async Task DisposeRunsInTheFixedOrder()
    {
        List<string> calls = [];
        TuiShutdown shutdown = new(
            () =>
            {
                calls.Add("tasks");

                return Task.CompletedTask;
            },
            () =>
            {
                calls.Add("dialogue");

                return Task.CompletedTask;
            },
            () =>
            {
                calls.Add("container");

                return ValueTask.CompletedTask;
            });

        await shutdown.DisposeAsync();

        Assert.Equal(["tasks", "dialogue", "container"], calls);
    }

    [Fact(DisplayName = "收口任一步抛异常也不跳过后续步骤")]
    public async Task FailedStepDoesNotSkipTheRest()
    {
        List<string> calls = [];
        TuiShutdown shutdown = new(
            () =>
            {
                calls.Add("tasks");

                return Task.FromException(new InvalidOperationException("关停失败"));
            },
            () =>
            {
                calls.Add("dialogue");

                return Task.CompletedTask;
            },
            () =>
            {
                calls.Add("container");

                return ValueTask.CompletedTask;
            });

        await Assert.ThrowsAsync<InvalidOperationException>(() => shutdown.DisposeAsync().AsTask());
        Assert.Equal(["tasks", "dialogue", "container"], calls);
    }

    /// <summary>一套内存文件访问与内存租约组成的工作目录。</summary>
    private sealed class TestWorkspace
    {
        private TestWorkspace(string root, InMemoryWorkspaceFiles files, InMemoryTaskLeaseStores leases)
        {
            Files = files;
            Leases = leases;
            Paths = KuroePaths.At(root);
        }

        public KuroePaths Paths { get; }

        public InMemoryWorkspaceFiles Files { get; }

        public InMemoryTaskLeaseStores Leases { get; }

        /// <summary>建一套工作目录，给出流程文件时写进配置目录。</summary>
        public static TestWorkspace Create(string? flows)
        {
            string root = Path.Combine(Path.GetTempPath(), "kuroe-tui-tests", Guid.NewGuid().ToString("N"));
            InMemoryWorkspaceFiles files = new();
            TestWorkspace workspace = new(root, files, new InMemoryTaskLeaseStores());
            if (flows is not null)
            {
                files.AddFile(Path.Combine(workspace.Paths.ConfigDirectory, "flows.flow.json"), flows);
            }

            return workspace;
        }

        public TuiStartup Assemble() =>
            TuiSession.Assemble(
                Paths,
                Path.Combine(Paths.WorkingDirectory, "source"),
                new TuiAssemblyOptions { Files = Files, LeaseStores = Leases.Create });
    }
}