using ErrorOr;

namespace Kuroe.Host.Composition.CatalogModel.FileSystem;

/// <summary>目录文件读写的错误码。</summary>
internal static class CatalogFileErrorCodes
{
    /// <summary>读取目录文件失败。</summary>
    public const string Read = "CatalogFile.Read";

    /// <summary>写入目录文件失败。</summary>
    public const string Write = "CatalogFile.Write";

    /// <summary>文件参数不是合法路径。</summary>
    public const string InvalidPath = "CatalogFile.InvalidPath";

    /// <summary>导出目标指向正在使用的目录文件。</summary>
    public const string OverwritesCatalog = "CatalogFile.OverwritesCatalog";
}

/// <summary>目录文件读写的错误构造。</summary>
static class CatalogFileErrors
{
    public static Error Read(string path, string message) =>
        Error.Failure(CatalogFileErrorCodes.Read, $"读取 {path} 失败：{message}");

    public static Error Write(string path, string message) =>
        Error.Failure(CatalogFileErrorCodes.Write, $"写入 {path} 失败：{message}");

    public static Error InvalidPath(string path, string message) =>
        Error.Validation(CatalogFileErrorCodes.InvalidPath, $"文件参数不是合法路径：{path}（{message}）");

    public static Error OverwritesCatalog(string path) =>
        Error.Validation(CatalogFileErrorCodes.OverwritesCatalog,
            $"{path} 是在用的目录文件，导出会抹掉其中全部凭据，换别的文件名。");
}
