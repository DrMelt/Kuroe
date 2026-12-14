using ErrorOr;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.Platform;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Configuration.FileSystem;

/// <summary>启动参数里工作目录的解析。</summary>
public sealed class KuroePathsTests
{
    [Fact(DisplayName = "缺失或空白时使用进程目录")]
    public void MissingOrBlankUsesTheProcessDirectory()
    {
        string cwd = Directory.GetCurrentDirectory();

        Assert.Equal(cwd, KuroePaths.Resolve(null).Value.WorkingDirectory);
        Assert.Equal(cwd, KuroePaths.Resolve(string.Empty).Value.WorkingDirectory);
        Assert.Equal(cwd, KuroePaths.Resolve("   ").Value.WorkingDirectory);
    }

    [Fact(DisplayName = "相对路径转为绝对路径")]
    public void RelativePathBecomesAbsolute()
    {
        Assert.Equal(Path.GetFullPath("workspace"), KuroePaths.Resolve("workspace").Value.WorkingDirectory);
        Assert.Equal(Path.GetFullPath(".."), KuroePaths.Resolve("..").Value.WorkingDirectory);
    }

    [Fact(DisplayName = "助手记录位于助手目录下")]
    public void AssistantRecordsLiveUnderTheAssistantDirectory()
    {
        KuroePaths paths = KuroePaths.At(Path.Combine(Path.GetTempPath(), "kuroe-paths"));

        Assert.Equal(Path.Combine(paths.WorkingDirectory, ".kuroe_assistant"), paths.AssistantDirectory);
        Assert.Equal(Path.Combine(paths.AssistantDirectory, "records"), paths.AssistantRecordsDirectory);
        Assert.NotEqual(paths.RecordsDirectory, paths.AssistantRecordsDirectory);
    }

    [Fact(DisplayName = "非法路径被拒绝")]
    public void InvalidPathIsRejected()
    {
        ErrorOr<KuroePaths> result = KuroePaths.Resolve("bad\u0000path");

        Assert.True(result.IsError);
        Assert.Equal(ErrorCodes.WorkDirectoryInvalid, result.FirstError.Code);
        Assert.Contains("不是合法路径", result.FirstError.Description);
    }
}