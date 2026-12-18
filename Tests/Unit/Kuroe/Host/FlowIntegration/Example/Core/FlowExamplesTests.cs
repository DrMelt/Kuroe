using ErrorOr;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.Host.FlowIntegration.Library;
using Kuroe.Host.Platform;
using Kuroe.Host.FlowIntegration.HostInput;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.FlowIntegration.Example.Tests;

/// <summary>示例安装：只在配置目录不存在时创建流程文件与宿主开始输入表。</summary>
public sealed class FlowExamplesTests
{
    /// <summary>桩流程库给出的安装失败错误码。</summary>
    private const string InstallFailure = "Test.InstallFailure";

    private readonly string _root = FixedTestRoot.Of("flow-examples-tests");
    private readonly InMemoryWorkspaceFiles _files = new();

    private string ConfigDirectory => Path.Combine(_root, ".kuroe", "config");

    private string HostInputsFile => Path.Combine(ConfigDirectory, "hostStartInputs.json");

    private string FlowFile => Path.Combine(ConfigDirectory, "flows", "快速开始.flow.json");

    private static FlowExample Example => new(
        "快速开始",
        "按目标撰写一篇短文并保存到本次任务目录",
        Path.Combine("flows", "快速开始.flow.json"),
        "flow",
        new Dictionary<PortName, string>
        {
            [new PortName("任务目录")] = StartSources.Task,
            [new PortName("模型")] = StartSources.Model,
        });

    [Fact(DisplayName = "配置目录不存在时创建流程文件与宿主开始输入表")]
    public void InstallCreatesBothFilesWhenTheConfigDirectoryIsMissing()
    {
        StubFlowLibrary library = new() { Target = FlowFile };
        FlowExamples examples = Create(library);

        ErrorOr<FlowExampleInstall> installed = examples.Install("快速开始");

        Assert.False(installed.IsError);
        Assert.Equal(FlowFile, installed.Value.FlowFile);
        Assert.Equal(HostInputsFile, installed.Value.HostStartInputsFile);
        Assert.True(library.Imported);
        Assert.Equal(Example.FlowFile, library.RelativePath);
        Assert.Equal(Example.FlowText, library.Text);
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> table =
            new HostStartInputsStore(HostInputsFile, _files).Load().Value;
        Assert.Equal(StartSources.Task, table["快速开始"]["任务目录"]);
        Assert.Equal(StartSources.Model, table["快速开始"]["模型"]);
    }

    [Fact(DisplayName = "配置目录存在时拒绝创建")]
    public void InstallRefusesWhenTheConfigDirectoryExists()
    {
        _files.AddDirectory(ConfigDirectory);
        StubFlowLibrary library = new() { Target = FlowFile };
        FlowExamples examples = Create(library);

        ErrorOr<FlowExampleInstall> installed = examples.Install("快速开始");

        installed.AssertErrorCode(FlowExampleErrorCodes.ConfigurationExists);
        Assert.False(library.Imported);
        Assert.False(_files.FileExists(HostInputsFile));
    }

    [Fact(DisplayName = "只有非配置目录时仍允许创建示例")]
    public void InstallCreatesTheConfigDirectoryWhenOnlyRuntimeDirectoriesExist()
    {
        _files.AddDirectory(Path.Combine(_root, ".kuroe", "tasks"));
        _files.AddDirectory(Path.Combine(_root, ".kuroe", "assistant"));
        StubFlowLibrary library = new() { Target = FlowFile };
        FlowExamples examples = Create(library);

        ErrorOr<FlowExampleInstall> installed = examples.Install("快速开始");

        Assert.False(installed.IsError);
        Assert.Equal(FlowFile, installed.Value.FlowFile);
        Assert.True(library.Imported);
        Assert.True(_files.FileExists(HostInputsFile));
    }

    [Fact(DisplayName = "未知示例拒绝安装")]
    public void InstallRefusesAnUnknownExample()
    {
        StubFlowLibrary library = new() { Target = FlowFile };
        FlowExamples examples = Create(library);

        ErrorOr<FlowExampleInstall> installed = examples.Install("不存在");

        installed.AssertErrorCode(FlowExampleErrorCodes.Unknown);
        Assert.False(library.Imported);
        Assert.False(_files.DirectoryExists(ConfigDirectory));
    }

    [Fact(DisplayName = "流程安装失败时删除本次创建的文件与空目录")]
    public void InstallRemovesCreatedFilesWhenTheFlowCannotBeInstalled()
    {
        StubFlowLibrary library = new()
        {
            Target = FlowFile,
            Failure = Error.Validation(InstallFailure, "流程不可用。"),
        };
        FlowExamples examples = Create(library);

        ErrorOr<FlowExampleInstall> installed = examples.Install("快速开始");

        installed.AssertErrorsContainCode(InstallFailure);
        Assert.False(_files.FileExists(HostInputsFile));
        Assert.False(_files.DirectoryExists(ConfigDirectory));
    }

    [Fact(DisplayName = "开始输入表写入失败时不删除已有文件")]
    public void InstallDoesNotDeleteFilesWhenTheHostInputsWriteFails()
    {
        StubFlowLibrary library = new() { Target = FlowFile };
        StubHostInputsFile hostInputs = new(HostInputsFile, _files)
        {
            Written = "existing",
            Failure = Error.Conflict(ErrorCodes.TaskStartInput, "开始输入表已存在。"),
        };
        FlowExamples examples = new(library, hostInputs, ConfigDirectory, _files, [Example]);

        ErrorOr<FlowExampleInstall> installed = examples.Install("快速开始");

        installed.AssertErrorCode(ErrorCodes.TaskStartInput);
        Assert.False(library.Imported);
        Assert.True(_files.FileExists(HostInputsFile));
        Assert.Equal("existing", _files.ReadText(HostInputsFile));
    }

    private FlowExamples Create(StubFlowLibrary library) =>
        new(
            library,
            new HostStartInputsStore(HostInputsFile, _files),
            ConfigDirectory,
            _files,
            [Example]);

    /// <summary>记录安装请求的流程库替身，可返回失败。</summary>
    private sealed class StubFlowLibrary : IFlowLibrary
    {
        public FlowDescriptionSet Document => new([], []);

        public IReadOnlyList<FlowFailure> Failures => [];

        public bool Imported { get; private set; }

        public string? RelativePath { get; private set; }

        public string? Text { get; private set; }

        public string Target { get; init; } = "target";

        public Error? Failure { get; init; }

        public ErrorOr<FlowImport> Import(string source) => throw new NotSupportedException();

        public ErrorOr<FlowImport> ImportText(string relativePath, string text)
        {
            Imported = true;
            RelativePath = relativePath;
            Text = text;

            return Failure is { } failure
                ? failure
                : new FlowImport(Target, [new FlowName("快速开始")], [], []);
        }

        public ErrorOr<Success> Reload() => Result.Success;
    }

    /// <summary>可返回失败并可写入文件的开始输入表替身。</summary>
    private sealed class StubHostInputsFile(string file, InMemoryWorkspaceFiles files) : IHostStartInputsFile
    {
        public string File => file;

        public string? Written { get; init; }

        public Error? Failure { get; init; }

        public ErrorOr<Success> WriteNew(
            FlowName flow,
            IReadOnlyDictionary<PortName, string> bindings)
        {
            if (Written is { } text)
            {
                files.AddFile(file, text);
            }

            return Failure is { } failure ? failure : Result.Success;
        }
    }
}