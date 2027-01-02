using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Application.Tests;

/// <summary>会话装配：内存文件访问下按默认选项装配到容器，各失败点停下并给出错误，恢复报告合并后不阻断。</summary>
public sealed class KuroeSessionTests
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

        KuroeSessionStartup startup = workspace.Assemble();

        KuroeSessionStartup.Started started = Assert.IsType<KuroeSessionStartup.Started>(startup);
        Assert.Empty(started.Warnings);
        await using IKuroeSession session = started.Session;
        Assert.Empty(session.Restore().Failures);
        Assert.NotNull(session.Tasks);
        Assert.NotNull(session.Delivery);
    }

    [Fact(DisplayName = "默认工作目录没有任何流程文件时装配成功")]
    public async Task EmptyFlowLibraryAssembles()
    {
        TestWorkspace workspace = TestWorkspace.Create(null);

        KuroeSessionStartup.Started started = Assert.IsType<KuroeSessionStartup.Started>(workspace.Assemble());
        await using IKuroeSession session = started.Session;
        Assert.Empty(started.Warnings);
        Assert.Empty(session.Restore().Failures);
    }

    [Fact(DisplayName = "核心装配失败给出启动错误")]
    public void CoreAssemblyFailureIsReported()
    {
        TestWorkspace workspace = TestWorkspace.Create(null);
        workspace.Files.AddFile(Path.Combine(workspace.Paths.ConfigDirectory, "settings.json"), "{ 不是 JSON");

        KuroeSessionStartup.Rejected rejected = Assert.IsType<KuroeSessionStartup.Rejected>(workspace.Assemble());

        Assert.NotEmpty(rejected.Errors);
    }

    [Fact(DisplayName = "流程实现装配失败给出启动错误")]
    public void FlowIntegrationFailureIsReported()
    {
        TestWorkspace workspace = TestWorkspace.Create(null);
        workspace.Files.AddFile(Path.Combine(workspace.Paths.ConfigDirectory, "hostStartInputs.json"), "[1, 2]");

        KuroeSessionStartup.Rejected rejected = Assert.IsType<KuroeSessionStartup.Rejected>(workspace.Assemble());

        Assert.NotEmpty(rejected.Errors);
    }

    [Fact(DisplayName = "流程不可用即拒绝启动，不装配助手")]
    public void UnavailableFlowRejectsStartup()
    {
        TestWorkspace workspace = TestWorkspace.Create(UnknownKindFlow);

        KuroeSessionStartup.Rejected rejected = Assert.IsType<KuroeSessionStartup.Rejected>(workspace.Assemble());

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

        KuroeSessionStartup.Rejected rejected = Assert.IsType<KuroeSessionStartup.Rejected>(workspace.Assemble());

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

        KuroeSessionStartup.Started started = Assert.IsType<KuroeSessionStartup.Started>(workspace.Assemble());
        TaskLoadReport report = started.Session.Restore();

        Assert.Equal(2, report.Failures.Count);
    }

    [Fact(DisplayName = "第二次恢复返回空报告")]
    public void SecondRestoreReturnsAnEmptyReport()
    {
        TestWorkspace workspace = TestWorkspace.Create(null);
        workspace.Files.AddFile(
            Path.Combine(workspace.Paths.RecordsDirectory, "坏存档.json"),
            "{ 不是存档");
        KuroeSessionStartup.Started started = Assert.IsType<KuroeSessionStartup.Started>(workspace.Assemble());
        TaskLoadReport first = started.Session.Restore();
        TaskLoadReport second = started.Session.Restore();

        Assert.NotEmpty(first.Failures);
        Assert.Empty(second.Loaded);
        Assert.Empty(second.Busy);
        Assert.Empty(second.Failures);
    }

    [Fact(DisplayName = "启动摘要取装配时的快照，不随后续目录改动变化")]
    public async Task StartupSummaryIsASnapshotTakenAtAssembly()
    {
        TestWorkspace workspace = TestWorkspace.Create(InputFlow);
        KuroeSessionStartup.Started started = Assert.IsType<KuroeSessionStartup.Started>(workspace.Assemble());
        await using IKuroeSession session = started.Session;
        StartupSummary summary = session.Summary;

        session.Catalog.AddProvider("测试", "https://example.invalid/v1", "key").ThrowIfError();

        Assert.Same(summary, session.Summary);
        Assert.Equal(0, summary.Providers);
        Assert.Single(session.Catalog.Read().Providers);
    }

    [Fact(DisplayName = "未知会话模式返回模式错误而不查找会话")]
    public async Task UnknownSessionModeIsRejectedBeforeLookup()
    {
        TestWorkspace workspace = TestWorkspace.Create(InputFlow);
        KuroeSessionStartup.Started started = Assert.IsType<KuroeSessionStartup.Started>(workspace.Assemble());
        await using IKuroeSession session = started.Session;

        ErrorOr<Success> changed = session.Assistant.ChangeMode(new TaskId(1), "没有这种模式");

        Assert.True(changed.IsError);
        Assert.Equal("Dialogue.Mode", changed.FirstError.Code);
    }

    [Fact(DisplayName = "非法会话工具路径返回工具错误而不查找会话")]
    public async Task InvalidSessionToolsAreRejectedBeforeLookup()
    {
        TestWorkspace workspace = TestWorkspace.Create(InputFlow);
        KuroeSessionStartup.Started started = Assert.IsType<KuroeSessionStartup.Started>(workspace.Assemble());
        await using IKuroeSession session = started.Session;

        ErrorOr<Success> changed = session.Assistant.ChangeTools(new TaskId(1), "/bad\nfile/read");

        Assert.True(changed.IsError);
        Assert.Equal("Dialogue.Tools", changed.FirstError.Code);
    }

    [Fact(DisplayName = "合法会话工具路径通过端口转交，未知会话按任务不存在拒绝")]
    public async Task ValidSessionToolsAreForwardedToTheHost()
    {
        TestWorkspace workspace = TestWorkspace.Create(InputFlow);
        KuroeSessionStartup.Started started = Assert.IsType<KuroeSessionStartup.Started>(workspace.Assemble());
        await using IKuroeSession session = started.Session;

        ErrorOr<Success> missing = session.Assistant.ChangeTools(new TaskId(1), "file/read");

        Assert.True(missing.IsError);
        Assert.Equal(FlowErrorCodes.TaskNotFound, missing.FirstError.Code);
    }

    [Fact(DisplayName = "工具目录把已配置 MCP 服务暴露为可写前缀但不加入工具条目")]
    public async Task ToolCatalogExposesMcpPrefixes()
    {
        TestWorkspace workspace = TestWorkspace.Create(InputFlow);
        workspace.Files.AddFile(Path.Combine(workspace.Paths.ConfigDirectory, "mcp.json"), """
            {
              "Servers": [
                { "Name": "files", "Transport": "stdio", "Command": "npx" },
                { "Name": "remote", "Transport": "http", "Endpoint": "https://example.invalid/mcp" }
              ]
            }
            """);
        KuroeSessionStartup.Started started = Assert.IsType<KuroeSessionStartup.Started>(workspace.Assemble());
        await using IKuroeSession session = started.Session;

        Assert.Equal(["mcp/files", "mcp/remote"], session.Tools.Prefixes());
        Assert.DoesNotContain(session.Tools.All(), entry => entry.Path.StartsWith("mcp", StringComparison.Ordinal));
    }

    /// <summary>一套内存文件访问与内存租约组成的工作目录。</summary>
    private sealed class TestWorkspace
    {
        private TestWorkspace(string root, InMemoryWorkspaceFiles files, InMemoryTaskLeaseStores leases)
        {
            Files = files;
            Leases = leases;
            Paths = KuroeWorkspaces.At(root);
        }

        public KuroeWorkspaceLayout Paths { get; }

        public InMemoryWorkspaceFiles Files { get; }

        public InMemoryTaskLeaseStores Leases { get; }

        /// <summary>建一套工作目录，给出流程文件时写进配置目录。</summary>
        public static TestWorkspace Create(string? flows)
        {
            string root = FixedTestRoot.Of("tui-session-tests");
            InMemoryWorkspaceFiles files = new();
            TestWorkspace workspace = new(root, files, new InMemoryTaskLeaseStores());
            if (flows is not null)
            {
                files.AddFile(Path.Combine(workspace.Paths.ConfigDirectory, "flows.flow.json"), flows);
            }

            return workspace;
        }

        public KuroeSessionStartup Assemble() =>
            KuroeSession.Assemble(
                Paths,
                Path.Combine(Paths.WorkingDirectory, "source"),
                new ApplicationAssemblyOptions { Files = Files, LeaseStores = Leases.Create });
    }
}
