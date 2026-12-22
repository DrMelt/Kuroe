using ErrorOr;
using FileSystem.Contract;
using Kuroe.Host.FlowIntegration.Library;
using Kuroe.Host.FlowIntegration.HostInput;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.Example;

/// <summary>内置示例的安装编排：配置目录不存在时创建流程文件与宿主开始输入表。</summary>
public sealed class FlowExamples(
    IFlowLibrary library,
    IHostStartInputsFile hostInputs,
    string configDirectory,
    IWorkspaceFiles files,
    IReadOnlyList<FlowExample> examples) : IFlowExamples
{
    private readonly string _configDirectory = Path.GetFullPath(configDirectory);
    private readonly IFlowLibrary _library = library;
    private readonly IHostStartInputsFile _hostInputs = hostInputs;
    private readonly IWorkspaceFiles _files = files;

    /// <inheritdoc/>
    public IReadOnlyList<FlowExample> All => examples;

    /// <inheritdoc/>
    public ErrorOr<FlowExampleInstall> Install(string name)
    {
        FlowExample? example = examples.FirstOrDefault(
            candidate => string.Equals(candidate.Name, name.Trim(), StringComparison.Ordinal));
        if (example is null)
        {
            return [Error.Validation(FlowExampleErrorCodes.Unknown, $"示例 {name} 不存在。")];
        }

        if (_files.DirectoryExists(_configDirectory) || _files.FileExists(_configDirectory))
        {
            return
            [
                Error.Validation(
                    FlowExampleErrorCodes.ConfigurationExists,
                    $"工作目录已有配置目录 {_configDirectory}。示例只在没有配置时创建。"),
            ];
        }

        ErrorOr<Success> written = _hostInputs.WriteNew(new FlowName(example.Name), example.HostStartInputs);
        if (written.IsError)
        {
            return Failure(written.ErrorsOrEmptyList, deleteHostInputs: false);
        }

        ErrorOr<FlowImport> imported = _library.ImportText(example.FlowFile, example.FlowText);
        if (imported.IsError)
        {
            return Failure(imported.ErrorsOrEmptyList, deleteHostInputs: true);
        }

        return new FlowExampleInstall(imported.Value.Target, _hostInputs.File);
    }

    /// <summary>安装失败时删除本次创建的文件与空目录，清理失败一并给出。</summary>
    private ErrorOr<FlowExampleInstall> Failure(IReadOnlyList<Error> errors, bool deleteHostInputs)
    {
        try
        {
            if (deleteHostInputs)
            {
                DeleteIfExists(_hostInputs.File);
            }

            DeleteEmptyTree(_configDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return
            [
                .. errors,
                Error.Failure(FlowExampleErrorCodes.Rollback, $"清理 {_configDirectory} 失败：{ex.Message}"),
            ];
        }

        return [.. errors];
    }

    private void DeleteIfExists(string file)
    {
        if (_files.FileExists(file))
        {
            _files.DeleteFile(file);
        }
    }

    private void DeleteEmptyTree(string directory)
    {
        if (!_files.DirectoryExists(directory) || _files.IsReparsePoint(directory))
        {
            return;
        }

        foreach (string child in _files.Directories(directory))
        {
            DeleteEmptyTree(child);
        }

        if (_files.Files(directory).Count == 0 && _files.Directories(directory).Count == 0)
        {
            _files.DeleteDirectory(directory, recursive: false);
        }
    }
}