using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Runner.File.Tests;

/// <summary>文件节点的读写边界：读取截断与写入长度上限。路径取固定根路径，不依赖进程目录。</summary>
public sealed class FileContentTests
{
    private const int ReadLimit = 8000;

    private const int WriteLimit = 40000;

    private readonly InMemoryWorkspaceFiles _files = new InMemoryWorkspaceFiles()
        .AddDirectory(FixedTestRoot.Of("file-content-tests"));
    private readonly string _input = FixedTestRoot.Of("file-content-tests", "big.txt");
    private readonly string _output = FixedTestRoot.Of("file-content-tests", "out.txt");

    [Fact(DisplayName = "读取按上限截断并标记截断")]
    public void ReadTruncatesAtTheLimit()
    {
        _files.AddFile(_input, new string('a', ReadLimit + 10));

        FileContent.FileReadContent content = FileContent.Read(_files, _input, ReadLimit);

        Assert.Equal(ReadLimit + FileContent.TruncationMark.Length, content.Text.Length);
        Assert.EndsWith(FileContent.TruncationMark, content.Text);
        Assert.True(content.Truncated);
    }

    [Fact(DisplayName = "没有上限时读取返回整个文件")]
    public void ReadWithoutALimitReturnsTheWholeFile()
    {
        string expected = new('a', ReadLimit + 10);
        _files.AddFile(_input, expected);

        FileContent.FileReadContent content = FileContent.Read(_files, _input, 0);

        Assert.Equal(expected, content.Text);
        Assert.False(content.Truncated);
    }

    [Fact(DisplayName = "读取在上限处不标记截断")]
    public void ReadAtTheLimitIsNotTruncated()
    {
        string expected = new('a', ReadLimit);
        _files.AddFile(_input, expected);

        FileContent.FileReadContent content = FileContent.Read(_files, _input, ReadLimit);

        Assert.Equal(expected, content.Text);
        Assert.False(content.Truncated);
    }

    [Fact(DisplayName = "写入拒绝超出上限的内容")]
    public void WriteRejectsContentOverTheLimit()
    {
        FileContent.FileWriteContent written =
            FileContent.Write(_files, _output, new string('a', WriteLimit + 1), WriteLimit);

        Assert.False(written.Written);
        Assert.Contains($"写入内容超过上限 {WriteLimit} 字符", written.Rejection);
        Assert.False(_files.FileExists(_output));
    }

    [Fact(DisplayName = "写入在上限处保留内容")]
    public void WriteKeepsContentAtTheLimit()
    {
        string content = new('a', WriteLimit);

        FileContent.FileWriteContent written = FileContent.Write(_files, _output, content, WriteLimit);

        Assert.True(written.Written);
        Assert.Null(written.Rejection);
        Assert.Equal(content, _files.ReadText(_output));
    }

    [Fact(DisplayName = "没有上限时写入保留长内容")]
    public void WriteWithoutALimitKeepsLongContent()
    {
        string content = new('a', WriteLimit + 10);

        FileContent.FileWriteContent written = FileContent.Write(_files, _output, content, 0);

        Assert.True(written.Written);
        Assert.Equal(content, _files.ReadText(_output));
    }
}
