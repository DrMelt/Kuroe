using System.Text;
using ErrorOr;
using Files.Shared;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Ability.Tool.FileAccess.Shared.FilePaths;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess;

/// <summary>根目录内的文件访问：路径解析与越界拒绝，按行号范围读取并保留每行终止符。
/// 不解析链接，根目录内指向外部的符号链接、目录联接点与硬链接不被拦截。</summary>
/// <param name="root">路径参数的解析基准目录，绝对路径。</param>
/// <param name="boundary">允许的边界目录，绝对路径。</param>
/// <param name="rootName">基准目录名，空路径的展示名由它拼出。</param>
/// <param name="boundaryName">边界目录名，越界拒绝文案由它拼出。</param>
/// <param name="files">文件访问实现。</param>
/// <param name="access">路径准入，非空时拒绝命中的路径。</param>
public sealed class FileScope(
    ResolvedPath root,
    ResolvedPath boundary,
    string rootName,
    string boundaryName,
    IWorkspaceFiles files,
    ToolFilePathAccess? access = null) : IFileScope
{
    private readonly ResolvedPath _root = root;
    private readonly string _rootName = rootName;
    private readonly IWorkspaceFiles _files = files;
    private readonly ToolFilePathAccess? _access = access;

    /// <summary>路径解析基准与边界相同的根目录。</summary>
    public FileScope(ResolvedPath root, string name, IWorkspaceFiles files)
        : this(root, root, name, name, files)
    {
    }

    /// <summary>根目录的绝对路径。</summary>
    public ResolvedPath Root => _root;
    /// <summary>建立作用域时的绑定错误，非空时所有解析都返回它。</summary>
    public Error? BindingError { get; init; }

    /// <summary>路径参数的解析范围，解析基准是根目录，边界是边界目录。</summary>
    public ToolFilePathScope PathScope { get; } = new(root, boundary, boundaryName);

    /// <summary>把相对路径解析为根目录内的绝对路径，越界、命中准入拒绝或不可解析时给出拒绝错误。</summary>
    public ErrorOr<ResolvedPath> Resolve(PathArgument path) =>
        BindingError is { } error ? error : PathScope.Resolve(path, _access);

    /// <summary>解析路径并返回存在的条目。</summary>
    public ErrorOr<IResolvedEntry> Entry(PathArgument path)
    {
        ErrorOr<ResolvedPath> resolved = Resolve(path);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        return CreateEntry(resolved.Value, path);
    }

    /// <summary>解析路径并要求目标是已存在文件。</summary>
    public ErrorOr<IResolvedFile> File(PathArgument path, string listFunction = "ListDirectory")
    {
        ErrorOr<ResolvedPath> resolved = Resolve(path);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        if (WorkspacePath.IsSame(resolved.Value.Value, _root.Value) || _files.DirectoryExists(resolved.Value.Value))
        {
            return ToolErrors.Path($"{Display(path)} 是目录，用 {listFunction} 列出它的条目。");
        }

        if (!_files.FileExists(resolved.Value.Value))
        {
            return ToolErrors.Path($"{Display(path)} 不存在。");
        }

        return new ResolvedFile(this, _files, resolved.Value, Display(path));
    }

    /// <summary>解析路径并要求目标是已存在目录。</summary>
    public ErrorOr<IResolvedDirectory> Directory(PathArgument path, string fileFunction = "ReadFile")
    {
        ErrorOr<ResolvedPath> resolved = Resolve(path);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        if (!WorkspacePath.IsSame(resolved.Value.Value, _root.Value) && _files.FileExists(resolved.Value.Value))
        {
            return ToolErrors.Path($"{Display(path)} 是文件，用 {fileFunction} 读取它的内容。");
        }

        if (!WorkspacePath.IsSame(resolved.Value.Value, _root.Value) && !_files.DirectoryExists(resolved.Value.Value))
        {
            return ToolErrors.Path($"{Display(path)} 不存在。");
        }

        return new ResolvedDirectory(this, _files, resolved.Value, Display(path));
    }

    /// <summary>解析路径并返回文件目标，文件可以不存在。</summary>
    public ErrorOr<IResolvedFile> FileTarget(PathArgument path)
    {
        ErrorOr<ResolvedPath> resolved = Resolve(path);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        if (WorkspacePath.IsSame(resolved.Value.Value, _root.Value) || _files.DirectoryExists(resolved.Value.Value))
        {
            return ToolErrors.Path($"{Display(path)} 是目录，不能写入。");
        }

        return new ResolvedFile(this, _files, resolved.Value, Display(path));
    }

    private ErrorOr<IResolvedEntry> CreateEntry(ResolvedPath resolved, PathArgument path)
    {
        if (WorkspacePath.IsSame(resolved.Value, _root.Value))
        {
            return new ResolvedDirectory(this, _files, resolved, Display(path));
        }

        if (_files.DirectoryExists(resolved.Value))
        {
            return new ResolvedDirectory(this, _files, resolved, Display(path));
        }

        if (_files.FileExists(resolved.Value))
        {
            return new ResolvedFile(this, _files, resolved, Display(path));
        }

        return ToolErrors.Path($"{Display(path)} 不存在。");
    }

    /// <summary>该条目是否被作用域或给定准入规则排除。</summary>
    internal bool IsDeniedByAccess(ResolvedPath path, ToolFilePathAccess? access = null) =>
        access is null
            ? _access is not null && !_access.Allows(path, _root)
            : !access.Allows(path, _root);
    /// <summary>列出根目录内目录的直接子项，按名字序数排序。目标是文件或不存在时给出拒绝错误。
    /// fileFunction 是提示里指出的读取函数名。</summary>
    public ErrorOr<IReadOnlyList<DirectoryEntry>> ListEntries(PathArgument path, string fileFunction)
    {
        ErrorOr<ResolvedPath> resolved = Resolve(path);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        if (!WorkspacePath.IsSame(resolved.Value.Value, _root.Value) && _files.FileExists(resolved.Value.Value))
        {
            return ToolErrors.Path($"{Display(path)} 是文件，用 {fileFunction} 读取它的内容。");
        }

        if (!WorkspacePath.IsSame(resolved.Value.Value, _root.Value) && !_files.DirectoryExists(resolved.Value.Value))
        {
            return ToolErrors.Path($"{Display(path)} 不存在。");
        }

        try
        {
            return _files.Entries(resolved.Value.Value)
                .Select(entry => new DirectoryEntry(Path.GetFileName(entry), _files.DirectoryExists(entry)))
                .OrderBy(entry => entry.Name, StringComparer.Ordinal)
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.ReadFailed($"列目录 {Display(path)} 失败：{ex.Message}");
        }
    }

    /// <summary>读取根目录内文件指定行号范围的内容，保留行尾终止符。
    /// 行号从 1 起，结束行省略或超出文件长度时读到文件尾，起始行超出文件长度时给出拒绝错误。
    /// characterBudget 是保留内容与终止符的字符预算，lineCharacterBudget 是含终止符的单行行长上限。
    /// listFunction 是提示里指出的列目录函数名。</summary>
    public ErrorOr<SourceLineReadResult> ReadRange(
        PathArgument path,
        int from,
        int? to,
        int characterBudget,
        int lineCharacterBudget,
        string listFunction)
    {
        if (from < 1)
        {
            return ToolErrors.Argument("起始行号 from 从 1 起。");
        }

        if (to is { } end && end < from)
        {
            return ToolErrors.Argument("结束行号 to 不能小于起始行号 from。");
        }

        if (characterBudget < 1)
        {
            return ToolErrors.Argument("字符预算必须大于 0。");
        }

        if (lineCharacterBudget < 1)
        {
            return ToolErrors.Argument("单行字符预算必须大于 0。");
        }

        ErrorOr<ResolvedPath> file = ResolveFile(path, listFunction);
        return file.IsError
            ? file.ErrorsOrEmptyList
            : ReadLines(file.Value, path, from, to, characterBudget, lineCharacterBudget);
    }

    /// <summary>读取根目录内文件末尾指定行数，保留行尾终止符与真实行号。结果总是到达文件尾。</summary>
    public ErrorOr<SourceLineReadResult> ReadTail(
        PathArgument path,
        int tail,
        int characterBudget,
        int lineCharacterBudget,
        string listFunction)
    {
        if (tail < 1)
        {
            return ToolErrors.Argument($"参数 tail 要大于 0，收到 {tail}。");
        }

        if (characterBudget < 1)
        {
            return ToolErrors.Argument("字符预算必须大于 0。");
        }

        if (lineCharacterBudget < 1)
        {
            return ToolErrors.Argument("单行字符预算必须大于 0。");
        }

        ErrorOr<ResolvedPath> file = ResolveFile(path, listFunction);
        if (file.IsError)
        {
            return file.ErrorsOrEmptyList;
        }

        try
        {
            using StreamReader reader = new(_files.OpenRead(file.Value.Value));
            return SourceLineReader.ReadTail(reader, tail, characterBudget, lineCharacterBudget);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.ReadFailed($"读取 {path.Value} 失败：{ex.Message}");
        }
    }

    /// <summary>按原文读取根目录内文件，最多读取字符上限加一个字符，用于判断是否截断。</summary>
    public ErrorOr<string> ReadRaw(PathArgument path, int characterBudget, string listFunction)
    {
        if (characterBudget < 1)
        {
            return ToolErrors.Argument("字符预算必须大于 0。");
        }

        ErrorOr<ResolvedPath> file = ResolveFile(path, listFunction);
        if (file.IsError)
        {
            return file.ErrorsOrEmptyList;
        }

        try
        {
            using StreamReader reader = new(
                _files.OpenRead(file.Value.Value),
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true);
            StringBuilder text = new();
            char[] buffer = new char[4096];
            int remaining = characterBudget + 1;

            while (remaining > 0)
            {
                int read = reader.Read(buffer, 0, Math.Min(buffer.Length, remaining));
                if (read == 0)
                {
                    break;
                }

                text.Append(buffer, 0, read);
                remaining -= read;
            }

            return text.ToString();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.ReadFailed($"读取 {path.Value} 失败：{ex.Message}");
        }
    }

    /// <summary>已解析文件是否存在。</summary>
    public bool FileExists(ResolvedPath path) => _files.FileExists(path.Value);

    /// <summary>已解析目录是否存在。</summary>
    public bool DirectoryExists(ResolvedPath path) => _files.DirectoryExists(path.Value);

    /// <summary>已解析目录的直接子项完整路径。</summary>
    public IReadOnlyList<ResolvedPath> Entries(ResolvedPath path) =>
        [.. _files.Entries(path.Value).Select(ResolvedPath.FromAbsolute)];

    /// <summary>打开已解析文件的读取流，调用方负责释放。</summary>
    public Stream OpenRead(ResolvedPath path) => _files.OpenRead(path.Value);

    /// <summary>读取已解析文件的全部字节。</summary>
    public byte[] ReadBytes(ResolvedPath path) => _files.ReadBytes(path.Value);

    /// <summary>已解析目录的直接子文件完整路径。</summary>
    public IReadOnlyList<ResolvedPath> Files(ResolvedPath path) =>
        [.. _files.Files(path.Value).Select(ResolvedPath.FromAbsolute)];

    /// <summary>已解析目录的直接子目录完整路径。</summary>
    public IReadOnlyList<ResolvedPath> Directories(ResolvedPath path) =>
        [.. _files.Directories(path.Value).Select(ResolvedPath.FromAbsolute)];

    /// <summary>已解析目录是否是重解析点。</summary>
    public bool IsReparsePoint(ResolvedPath path) => _files.IsReparsePoint(path.Value);
    /// <summary>取已解析文件的文件系统事实。</summary>
    public FileMetadata Inspect(ResolvedPath path) => ToMetadata(_files.Inspect(path.Value));

    /// <summary>把系统层的文件事实转换为文件访问契约的事实。</summary>
    private static FileMetadata ToMetadata(FileFacts facts) =>
        new(facts.Size, facts.Created, facts.LastWrite, facts.LastAccess, facts.Attributes);

    /// <summary>按编码写入已解析文件，编码的前导字节一并写入。父目录必须存在。</summary>
    public void WriteText(ResolvedPath path, string text, Encoding encoding) =>
        _files.WriteText(path.Value, text, encoding);

    /// <summary>按编码追加文本。父目录必须存在。</summary>
    public void AppendText(ResolvedPath path, string text, Encoding encoding) =>
        _files.AppendText(path.Value, text, encoding);

    /// <summary>建立已解析路径的目录，父目录缺失时一并建立。</summary>
    public void CreateDirectory(ResolvedPath path) => _files.CreateDirectory(path.Value);

    /// <summary>删除已解析路径的文件。</summary>
    public void DeleteFile(ResolvedPath path) => _files.DeleteFile(path.Value);

    /// <summary>删除已解析路径的目录。</summary>
    public void DeleteDirectory(ResolvedPath path, bool recursive) =>
        _files.DeleteDirectory(path.Value, recursive);

    /// <summary>移动已解析路径的文件。</summary>
    public void MoveFile(ResolvedPath source, ResolvedPath target) =>
        _files.MoveFile(source.Value, target.Value);

    /// <summary>移动已解析路径的目录。</summary>
    public void MoveDirectory(ResolvedPath source, ResolvedPath target) =>
        _files.MoveDirectory(source.Value, target.Value);
    /// <summary>解析到根目录内已存在的文件。目标是目录或不存在时给出拒绝错误。listFunction 是提示里指出的列目录函数名。</summary>
    public ErrorOr<ResolvedPath> ResolveFile(PathArgument path, string listFunction)
    {
        ErrorOr<ResolvedPath> resolved = Resolve(path);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        if (WorkspacePath.IsSame(resolved.Value.Value, _root.Value) || _files.DirectoryExists(resolved.Value.Value))
        {
            return ToolErrors.Path($"{path.Value} 是目录，用 {listFunction} 列出它的条目。");
        }

        if (!_files.FileExists(resolved.Value.Value))
        {
            return ToolErrors.Path($"{path.Value} 不存在。");
        }

        return resolved.Value;
    }

    /// <summary>读取文件指定行号范围，保留每行终止符。起始行超出文件长度时给出拒绝错误。</summary>
    private ErrorOr<SourceLineReadResult> ReadLines(
        ResolvedPath fullPath,
        PathArgument path,
        int from,
        int? to,
        int characterBudget,
        int lineCharacterBudget)
    {
        try
        {
            using StreamReader reader = new(_files.OpenRead(fullPath.Value));

            SourceLineReadResult read = SourceLineReader.Read(
                reader,
                from,
                to,
                characterBudget,
                lineCharacterBudget);
            if (read.Lines.Count == 0 && read.ToBeyondEnd && from > 1)
            {
                return ToolErrors.Argument($"起始行 {from} 超出文件长度，该范围没有内容。");
            }

            return read;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.ReadFailed($"读取 {path.Value} 失败：{ex.Message}");
        }
    }

    /// <summary>路径的展示。空路径即路径基准目录。</summary>
    public string Display(PathArgument path) => path == PathArgument.Root ? $"{_rootName}根" : path.Value;
}
