using System.Text;
using ErrorOr;
using FileSystem.Contract;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.FlowDescription.Json.Contract;
using Kuroe.Host.FlowIntegration.Library.FileSystem.Contract;

namespace Kuroe.Host.FlowIntegration.Library.FileSystem;

/// <summary>配置目录下的流程文件存取：递归发现节点库与流程文件，逐文件读取并原子写入安装目标。
/// 文本与流程描述的转换由格式实现承担。</summary>
public sealed class FlowStore(
    string configDirectory,
    string baseDirectory,
    INodeFormatReader nodeReader,
    IFlowFormatReader flowReader,
    IWorkspaceFiles files) : IFlowStore
{
    private readonly string _configDirectory = Path.GetFullPath(configDirectory);
    private readonly string _baseDirectory = Path.GetFullPath(baseDirectory);
    private readonly IWorkspaceFiles _files = files;

    /// <summary>工作目录根，用户给出的文件参数以此为基准。</summary>
    public string BaseDirectory => _baseDirectory;

    /// <summary>配置目录，流程文件在其中按后缀与任意层级发现。</summary>
    public string ConfigDirectory => _configDirectory;

    /// <summary>把文件参数解析为绝对路径，相对参数按工作目录解析。</summary>
    public ErrorOr<string> Resolve(string path)
    {
        try
        {
            return Path.GetFullPath(path, BaseDirectory);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            return [FlowFileErrors.InvalidPath(path, ex.Message)];
        }
    }

    /// <summary>递归读取配置目录下的全部流程文件。排除路径用于导入时替换目标文件，目录不存在或没有匹配文件时为空。</summary>
    public ErrorOr<FlowFileSet?> Load(string? excludePath = null)
    {
        if (!_files.DirectoryExists(_configDirectory))
        {
            return (FlowFileSet?)null;
        }

        List<FlowSourceFile> found = [];
        List<Error> errors = [];
        string? excluded = excludePath is null ? null : Path.GetFullPath(excludePath);
        Walk(_configDirectory, excluded, found, errors);
        if (errors.Count > 0)
        {
            return errors;
        }

        return found.Count == 0
            ? (FlowFileSet?)null
            : new FlowFileSet([.. found.OrderBy(file => file.DisplayPath, StringComparer.Ordinal)]);
    }

    /// <summary>读取导入源文件并计算安装目标。源文件在配置目录内时原地安装，其余文件安装到配置目录根。</summary>
    public ErrorOr<FlowFileInstall> ReadInstallSource(string source)
    {
        ErrorOr<string> resolved = Resolve(source);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        string path = resolved.Value;
        if (!_files.FileExists(path))
        {
            return [FlowFileErrors.Read(path, "文件不存在。")];
        }

        try
        {
            if (IsReparsePointFile(path))
            {
                return [FlowFileErrors.Read(path, "重解析点文件不参与装配。")];
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [FlowFileErrors.Read(path, ex.Message)];
        }

        if (FlowFileNames.KindOf(path) is not { } kind)
        {
            return [FlowFileErrors.Kind(path)];
        }

        ErrorOr<string> text = ReadText(path);
        if (text.IsError)
        {
            return text.ErrorsOrEmptyList;
        }

        ErrorOr<FlowSourceFile> parsed = Parse(path, kind, text.Value);
        if (parsed.IsError)
        {
            return parsed.ErrorsOrEmptyList;
        }

        bool inPlace = IsWithin(_configDirectory, path);
        string target = inPlace
            ? path
            : Path.GetFullPath(Path.Combine(_configDirectory, Path.GetFileName(path)));
        if (_files.FileExists(target))
        {
            try
            {
                if (IsReparsePointFile(target))
                {
                    return [FlowFileErrors.Read(target, "重解析点文件不参与装配。")];
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return [FlowFileErrors.Read(target, ex.Message)];
            }
        }

        FlowSourceFile installed = parsed.Value with
        {
            Path = target,
            DisplayPath = DisplayPath(target),
        };

        return new FlowFileInstall(installed, text.Value, inPlace);
    }

    /// <summary>从配置目录内的相对路径与文本计算安装计划，路径越出配置目录或后缀不符时返回错误。</summary>
    public ErrorOr<FlowFileInstall> ReadInstallText(string relativePath, string text)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
        {
            return [FlowFileErrors.InvalidPath(relativePath, "必须是配置目录内的相对路径。")];
        }

        string target;
        try
        {
            target = Path.GetFullPath(Path.Combine(_configDirectory, relativePath));
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            return [FlowFileErrors.InvalidPath(relativePath, ex.Message)];
        }

        if (!IsWithin(_configDirectory, target))
        {
            return [FlowFileErrors.InvalidPath(relativePath, "路径越出配置目录。")];
        }

        if (FlowFileNames.KindOf(target) is not { } kind)
        {
            return [FlowFileErrors.Kind(target)];
        }

        if (_files.FileExists(target))
        {
            try
            {
                if (IsReparsePointFile(target))
                {
                    return [FlowFileErrors.Read(target, "重解析点文件不参与装配。")];
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return [FlowFileErrors.Read(target, ex.Message)];
            }
        }

        ErrorOr<FlowSourceFile> parsed = Parse(target, kind, text);
        if (parsed.IsError)
        {
            return parsed.ErrorsOrEmptyList;
        }

        FlowSourceFile installed = parsed.Value with
        {
            Path = target,
            DisplayPath = DisplayPath(target),
        };

        return new FlowFileInstall(installed, text, InPlace: false);
    }

    /// <summary>原子写入安装目标。</summary>
    public ErrorOr<Success> Write(string target, string text)
    {
        try
        {
            _files.WriteTextAtomic(target, text);

            return Result.Success;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [FlowFileErrors.Write(target, ex.Message)];
        }
    }

    private void Walk(
        string directory,
        string? excluded,
        List<FlowSourceFile> found,
        List<Error> errors)
    {
        IReadOnlyList<string> childFiles;
        try
        {
            childFiles = _files.Files(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add(FlowFileErrors.Directory(directory, ex.Message));
            return;
        }

        foreach (string path in childFiles)
        {
            if (excluded is not null && PathEquals(path, excluded))
            {
                continue;
            }

            if (FlowFileNames.KindOf(path) is not { } kind)
            {
                continue;
            }

            try
            {
                if (IsReparsePointFile(path))
                {
                    continue;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(FlowFileErrors.Read(path, ex.Message));
                continue;
            }

            ErrorOr<FlowSourceFile> read = Parse(path, kind, ReadText(path));
            if (read.IsError)
            {
                errors.AddRange(read.ErrorsOrEmptyList);
                continue;
            }

            found.Add(read.Value);
        }

        IReadOnlyList<string> childDirectories;
        try
        {
            childDirectories = _files.Directories(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add(FlowFileErrors.Directory(directory, ex.Message));
            return;
        }

        foreach (string child in childDirectories.Where(child => !_files.IsReparsePoint(child)))
        {
            Walk(child, excluded, found, errors);
        }
    }

    private ErrorOr<FlowSourceFile> Parse(string path, FlowFileKind kind, ErrorOr<string> text)
    {
        if (text.IsError)
        {
            return text.ErrorsOrEmptyList;
        }

        string display = DisplayPath(path);
        if (kind == FlowFileKind.Nodes)
        {
            ErrorOr<IReadOnlyList<NodeDefinitionDescription>> nodes = nodeReader.Read(text.Value);

            return nodes.IsError
                ? InFile(path, nodes.ErrorsOrEmptyList)
                : new FlowSourceFile(Path.GetFullPath(path), display, kind, nodes.Value, []);
        }

        ErrorOr<IReadOnlyList<FlowEntry>> flows = flowReader.Read(text.Value);

        return flows.IsError
            ? InFile(path, flows.ErrorsOrEmptyList)
            : new FlowSourceFile(Path.GetFullPath(path), display, kind, [], flows.Value);
    }

    private ErrorOr<string> ReadText(string path)
    {
        try
        {
            using StreamReader reader = new(_files.OpenRead(path), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

            return reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [FlowFileErrors.Read(path, ex.Message)];
        }
    }

    private bool IsReparsePointFile(string path) =>
        (_files.Inspect(path).Attributes & FileAttributes.ReparsePoint) != 0;

    private string DisplayPath(string path) => Path.GetRelativePath(_configDirectory, Path.GetFullPath(path));

    private static bool IsWithin(string directory, string path)
    {
        string relative = Path.GetRelativePath(directory, path);

        return !Path.IsPathRooted(relative)
            && !relative.StartsWith("..", StringComparison.Ordinal);
    }

    private static bool PathEquals(string left, string right) =>
        string.Equals(
            Path.GetFullPath(left),
            Path.GetFullPath(right),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private static List<Error> InFile(string path, IReadOnlyList<Error> errors) =>
        [.. errors.Select(error => FlowFileErrors.Format($"{path}：{error.Description}"))];
}