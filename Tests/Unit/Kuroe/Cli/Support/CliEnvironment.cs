
using System.Text.Json;
using ApiHub.Shared.Models;
using ErrorOr;
using Kuroe.Host.Composition;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Host.FlowIntegration.GraphFlow;
using Kuroe.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using NeutralExecutionOutput = Kuroe.Kernel.Execution.Contract.PortContract.ExecutionOutput;
using NeutralExecutionReport = Kuroe.Kernel.Execution.Contract.Report.ExecutionReport;
using NeutralExecutionReportSource = Kuroe.Kernel.Execution.Contract.Report.ExecutionReportSource;
using NeutralExecutionRunner = Kuroe.Kernel.Execution.Contract.Runtime.IExecutionRunner;
using NeutralExecutionRunnerFactory = Kuroe.Kernel.Execution.Contract.Runtime.IExecutionRunnerFactory;
using NeutralExecutionParameters = Kuroe.Kernel.Execution.Contract.Request.IExecutionParameters;
using NeutralExecutionUsage = Kuroe.Kernel.Execution.Contract.Usage.ExecutionUsage;
using NeutralExecutionUsageSource = Kuroe.Kernel.Execution.Contract.Runtime.IExecutionUsageSource;

namespace Kuroe.Cli.Tests.Support;

/// <summary>在内存文件访问上装配一次 CLI 会话，用替身执行器驱动流程。</summary>
internal sealed class CliEnvironment : IAsyncDisposable
{
    private CliEnvironment(string root, InMemoryWorkspaceFiles files, InMemoryTaskLeaseStores leases, CliSession session, StubRunner runner)
    {
        Root = root;
        Files = files;
        Leases = leases;
        Session = session;
        Runner = runner;
    }

    /// <summary>工作目录根。</summary>
    public string Root { get; }

    /// <summary>内存文件访问，用例经它读写工作目录内的文件。</summary>
    public InMemoryWorkspaceFiles Files { get; }

    /// <summary>内存任务租约，用例经它探测租约占用。</summary>
    public InMemoryTaskLeaseStores Leases { get; }

    /// <summary>本次测试的 CLI 会话。</summary>
    public CliSession Session { get; }

    /// <summary>替身执行器。</summary>
    public StubRunner Runner { get; }

    /// <summary>按给定流程文件装配会话，并注册一个已选中的 fake 模型。顶层同时给出 HostStartInputs 时按宿主开始输入表另存一个文件。</summary>
    public static CliEnvironment Create(string flowsJson) => CreateEnvironment(flowsJson, addModel: true);

    /// <summary>装配没有配置目录与模型的会话，供示例创建使用。</summary>
    public static CliEnvironment CreateEmpty() => CreateEnvironment(null, addModel: false);

    /// <summary>在同一工作目录上再装配一次会话。</summary>
    public CliSession OpenSession()
    {
        ErrorOr<CliSession> created = Assemble(Root, Files, Leases, Runner);
        if (created.IsError)
        {
            throw new InvalidOperationException(string.Join('；', created.ErrorsOrEmptyList.Select(error => error.Description)));
        }

        return created.Value;
    }

    private static CliEnvironment CreateEnvironment(string? flowsJson, bool addModel)
    {
        string root = FixedTestRoot.Of("cli-tests");
        string config = Path.Combine(root, ".kuroe");
        InMemoryWorkspaceFiles files = new();
        if (flowsJson is not null)
        {
            WriteFlowFiles(files, config, flowsJson);
        }

        InMemoryTaskLeaseStores leases = new();

        StubRunner runner = new();
        ErrorOr<CliSession> created = Assemble(root, files, leases, runner);
        if (created.IsError)
        {
            throw new InvalidOperationException(string.Join('；', created.ErrorsOrEmptyList.Select(error => error.Description)));
        }

        CliSession session = created.Value;
        if (addModel)
        {
            session.Catalog.AddProvider("test", "https://example.invalid/v1", "key").ThrowIfError();
            session.Catalog.AddModel(
                ModelName.Create("fake").Value,
                ProviderName.Create("test").Value,
                ProviderModelName.Create("fake").Value).ThrowIfError();
            session.Models.Select(ModelName.Create("fake").Value).ThrowIfError();
        }

        return new CliEnvironment(root, files, leases, session, runner);
    }

    private static ErrorOr<CliSession> Assemble(
        string root,
        InMemoryWorkspaceFiles files,
        InMemoryTaskLeaseStores leases,
        StubRunner runner) =>
        CliSession.Create(
            root,
            services =>
            {
                for (int index = services.Count - 1; index >= 0; index--)
                {
                    if (services[index].ServiceType == typeof(NeutralExecutionRunnerFactory))
                    {
                        services.RemoveAt(index);
                    }
                }

                services.AddSingleton<NeutralExecutionRunnerFactory>(runner);
            },
            new GraphFlowOptions { LlmRunnerFactory = runner },
            new KuroeCompositionOptions
            {
                Files = files,
                LeaseStores = leases.Create,
                Time = TestTime.Clock(),
            });

    /// <summary>把测试夹具按顶层字段写成流程文件与宿主开始输入表，其余内容整体写进流程文件。</summary>
    private static void WriteFlowFiles(InMemoryWorkspaceFiles files, string config, string text)
    {
        text = LlmTestDefaults.ApplyJson(text);
        text = FlowTestDefaults.EnsureFromInputsJson(text);
        string flowsFile = Path.Combine(config, "flows.flow.json");
        try
        {
            using JsonDocument document = JsonDocument.Parse(text, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            });
            JsonElement root = document.RootElement;
            bool written = false;
            if (root.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in root.EnumerateObject())
                {
                    if (string.Equals(property.Name, "Flows", StringComparison.OrdinalIgnoreCase))
                    {
                        files.WriteTextAtomic(flowsFile, $"{{\"Flows\":{property.Value.GetRawText()}}}");
                        written = true;
                    }
                    else if (string.Equals(property.Name, "HostStartInputs", StringComparison.OrdinalIgnoreCase))
                    {
                        files.WriteTextAtomic(
                            Path.Combine(config, "hostStartInputs.json"),
                            $"{{\"HostStartInputs\":{property.Value.GetRawText()}}}");
                        written = true;
                    }
                }
            }

            if (!written)
            {
                files.WriteTextAtomic(flowsFile, text);
            }
        }
        catch (JsonException)
        {
            files.WriteTextAtomic(flowsFile, text);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await Session.DisposeAsync();
    }
}

/// <summary>不接模型的执行器：只播发固定文本，不提交端口产出。</summary>
internal sealed class StubRunner : NeutralExecutionRunnerFactory
{
    /// <summary>每次执行播发的文本。</summary>
    public string Text { get; set; } = "输出";

    /// <summary>执行器上报的模型请求用量，不设置时表示没有请求。</summary>
    public NeutralExecutionUsage Usage { get; set; } = NeutralExecutionUsage.None;

    public NeutralExecutionRunner Create(
        NeutralExecutionParameters parameters,
        IExecutionRequestEntry requests) =>
        new Run(this, requests);

    /// <summary>一次执行的运行器：过程记录随执行建立，运行委托给共享的替身状态。</summary>
    private sealed class Run(StubRunner owner, IExecutionRequestEntry requests)
        : NeutralExecutionRunner, NeutralExecutionUsageSource
    {
        private readonly NeutralExecutionReportSource _report = new(requests.Request.Executor);

        public NeutralExecutionReport Report => _report.Report;

        public event Action? ReportChanged
        {
            add => _report.ReportChanged += value;
            remove => _report.ReportChanged -= value;
        }

        public NeutralExecutionUsage Usage => owner.Usage;

        public Task<ErrorOr<NeutralExecutionOutput>> ExecuteAsync(CancellationToken cancellationToken)
        {
            requests.AppendContent("kuroe.record.assistant.reply.v1", "回复", owner.Text);

            return Task.FromResult<ErrorOr<NeutralExecutionOutput>>(
                NeutralExecutionOutput.FromPorts([]));
        }
    }
}

internal static class ErrorOrExtensions
{
    public static T ThrowIfError<T>(this ErrorOr<T> result) =>
        result.IsError
            ? throw new InvalidOperationException(string.Join('；', result.ErrorsOrEmptyList.Select(error => error.Description)))
            : result.Value;

    public static void ThrowIfError(this ErrorOr<Success> result)
    {
        if (result.IsError)
        {
            throw new InvalidOperationException(string.Join('；', result.ErrorsOrEmptyList.Select(error => error.Description)));
        }
    }
}