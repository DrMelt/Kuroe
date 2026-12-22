using System.Text;
using ApiHub.Json;
using ApiHub.Contract.Models;
using ErrorOr;
using FileSystem.Contract;

namespace Kuroe.Host.Composition.CatalogModel.FileSystem;

/// <summary>目录文件的读写，内容与 JSON 文本的转换交给 ApiHub。</summary>
sealed class CatalogStore(string file, string baseDirectory, IWorkspaceFiles files)
{
    private readonly string _file = Path.GetFullPath(file);
    private readonly string _baseDirectory = Path.GetFullPath(baseDirectory);
    private readonly IWorkspaceFiles _files = files;

    /// <summary>工作目录根，用户给出的文件参数以此为基准。</summary>
    public string BaseDirectory => _baseDirectory;

    /// <summary>路径是否指向目录文件本身，比较忽略大小写。</summary>
    public bool IsCatalogFile(string path) => string.Equals(Path.GetFullPath(path), _file,
        StringComparison.OrdinalIgnoreCase);

    /// <summary>读取目录文件，文件不存在时得到空目录。</summary>
    public ErrorOr<CatalogContents> Load() =>
        _files.FileExists(_file) ? Read(_file) : CatalogContents.Create([], []);

    /// <summary>把内容写入目录文件。</summary>
    public ErrorOr<Success> Save(CatalogContents contents) => Write(_file, contents);

    /// <summary>读取指定文件的内容。</summary>
    public ErrorOr<CatalogContents> Read(string path)
    {
        try
        {
            using StreamReader reader = new(_files.OpenRead(path), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

            return CatalogJson.Parse(reader.ReadToEnd());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [CatalogFileErrors.Read(path, ex.Message)];
        }
    }

    /// <summary>把内容写入指定文件。</summary>
    public ErrorOr<Success> Write(string path, CatalogContents contents)
    {
        try
        {
            _files.WriteTextAtomic(path, contents.ToJson());

            return Result.Success;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [CatalogFileErrors.Write(path, ex.Message)];
        }
    }
}
