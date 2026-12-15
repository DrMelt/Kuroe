using System.Text;
using FileSystem.Contract;
using Xunit;

namespace FileSystem.Tests;

/// <summary>系统文件访问的薄适配：编码与 BOM、目录枚举、文件事实与写入移动删除。本类验证的就是系统磁盘适配本身。</summary>
public sealed class SystemWorkspaceFilesTests : IDisposable
{
    private readonly SystemWorkspaceFiles _files = new();
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "kuroe-tests",
        "filesystem-system-workspace-files");

    public SystemWorkspaceFilesTests()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }

        _files.CreateDirectory(_root);
    }

    [Fact(DisplayName = "写入文本使用编码前导")]
    public void WriteTextUsesTheEncodingPreamble()
    {
        string path = Path.Combine(_root, "utf16.txt");

        _files.WriteText(path, "内容", Encoding.Unicode);
        byte[] bytes = _files.ReadBytes(path);

        Assert.Equal(new byte[] { 0xFF, 0xFE }, bytes[..2]);
        Assert.Equal("内容", Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2));
    }

    [Fact(DisplayName = "带 UTF-8 BOM 的写入保留 BOM")]
    public void WriteTextWithUtf8BomKeepsTheBom()
    {
        string path = Path.Combine(_root, "bom.txt");

        _files.WriteText(path, "内容", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        byte[] bytes = _files.ReadBytes(path);

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
    }

    [Fact(DisplayName = "条目区分文件与目录")]
    public void EntriesSplitFilesAndDirectories()
    {
        string file = Path.Combine(_root, "a.txt");
        string directory = Path.Combine(_root, "b");
        _files.WriteText(file, "x", new UTF8Encoding(false));
        _files.CreateDirectory(directory);

        Assert.Equal([file], _files.Files(_root));
        Assert.Equal([directory], _files.Directories(_root));
        Assert.Equal(2, _files.Entries(_root).Count);
        Assert.True(_files.FileExists(file));
        Assert.True(_files.DirectoryExists(directory));
    }

    [Fact(DisplayName = "检查报告大小与最后写入时间")]
    public void InspectReportsSizeAndLastWrite()
    {
        string path = Path.Combine(_root, "a.txt");
        DateTimeOffset lastWrite = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        _files.WriteText(path, "abc", new UTF8Encoding(false));
        File.SetLastWriteTimeUtc(path, lastWrite.UtcDateTime);

        FileFacts facts = _files.Inspect(path);

        Assert.Equal(3, facts.Size);
        Assert.Equal(lastWrite, facts.LastWrite);
    }

    [Fact(DisplayName = "移动与删除改变目录树")]
    public void MoveAndDeleteChangeTheTree()
    {
        string source = Path.Combine(_root, "a.txt");
        string target = Path.Combine(_root, "nested", "b.txt");
        _files.WriteText(source, "x", new UTF8Encoding(false));
        _files.CreateDirectory(Path.GetDirectoryName(target)
            ?? throw new InvalidOperationException($"目标 {target} 没有所在目录。"));

        _files.MoveFile(source, target);

        Assert.False(_files.FileExists(source));
        Assert.True(_files.FileExists(target));

        _files.DeleteDirectory(_root, recursive: true);

        Assert.False(_files.DirectoryExists(_root));
    }

    [Fact(DisplayName = "目录不是重解析点")]
    public void DirectoryIsNotAReparsePoint()
    {
        _files.CreateDirectory(_root);

        Assert.False(_files.IsReparsePoint(_root));
    }

    [Fact(DisplayName = "原子写入建立缺失的父目录且不带 BOM")]
    public void AtomicWriteCreatesMissingParentsWithoutABom()
    {
        string path = Path.Combine(_root, "nested", "deep", "a.json");

        _files.WriteTextAtomic(path, "内容");

        byte[] bytes = _files.ReadBytes(path);
        Assert.Equal("内容", Encoding.UTF8.GetString(bytes));
    }

    [Fact(DisplayName = "原子写入替换已有目标且不残留临时文件")]
    public void AtomicWriteReplacesAnExistingTargetWithoutLeftovers()
    {
        string path = Path.Combine(_root, "a.json");
        _files.WriteTextAtomic(path, "旧");

        _files.WriteTextAtomic(path, "新");

        Assert.Equal("新", Encoding.UTF8.GetString(_files.ReadBytes(path)));
        Assert.Equal([path], _files.Files(_root));
    }

    [Fact(DisplayName = "追加写入新文件时写入编码前导")]
    public void AppendCreatesAFileWithTheEncodingPreamble()
    {
        string path = Path.Combine(_root, "utf16.txt");

        _files.AppendText(path, "内容", Encoding.Unicode);

        byte[] bytes = _files.ReadBytes(path);
        Assert.Equal(new byte[] { 0xFF, 0xFE }, bytes[..2]);
        Assert.Equal("内容", Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2));
    }

    [Fact(DisplayName = "追加写入非空文件不重复写编码前导")]
    public void AppendDoesNotRepeatThePreambleForANonEmptyFile()
    {
        string path = Path.Combine(_root, "utf16.txt");
        _files.WriteText(path, "一", Encoding.Unicode);

        _files.AppendText(path, "二", Encoding.Unicode);

        byte[] bytes = _files.ReadBytes(path);
        Assert.Equal(new byte[] { 0xFF, 0xFE }, bytes[..2]);
        Assert.Equal("一二", Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2));
        Assert.Equal(1, bytes.AsSpan().Count((byte)0xFF));
    }

    [Fact(DisplayName = "追加写入空文件时写入编码前导")]
    public void AppendToAnEmptyFileWritesThePreamble()
    {
        string path = Path.Combine(_root, "utf16.txt");
        _files.WriteText(path, string.Empty, Encoding.Unicode);

        _files.AppendText(path, "内容", Encoding.Unicode);

        byte[] bytes = _files.ReadBytes(path);
        Assert.Equal(new byte[] { 0xFF, 0xFE }, bytes[..2]);
        Assert.Equal("内容", Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // 固定根目录可能已被清理或占用，收尾不再上报
        }
    }
}