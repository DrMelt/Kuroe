using ErrorOr;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.Platform;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Configuration.FileSystem;

/// <summary>启动参数里工作目录的解析。</summary>
public sealed class KuroePathsTests
{
    [Fact(DisplayName = "缺失或空白时与点目录给出同一工作目录")]
    public void MissingOrBlankMatchesTheDotDirectory()
    {
        string dot = KuroePaths.Resolve(".").Value.WorkingDirectory;

        Assert.Equal(dot, KuroePaths.Resolve(null).Value.WorkingDirectory);
        Assert.Equal(dot, KuroePaths.Resolve(string.Empty).Value.WorkingDirectory);
        Assert.Equal(dot, KuroePaths.Resolve("   ").Value.WorkingDirectory);
        Assert.True(Path.IsPathFullyQualified(dot));
    }

    [Fact(DisplayName = "相对路径按点目录解析为绝对路径")]
    public void RelativePathResolvesAgainstTheDotDirectory()
    {
        string dot = KuroePaths.Resolve(".").Value.WorkingDirectory;

        Assert.Equal(Path.Combine(dot, "workspace"), KuroePaths.Resolve("workspace").Value.WorkingDirectory);
        Assert.Equal(Path.GetDirectoryName(dot), KuroePaths.Resolve("..").Value.WorkingDirectory);
    }

    [Fact(DisplayName = "配置、任务与助手数据位于 .kuroe 下的独立目录")]
    public void DataDirectoriesLiveUnderTheKuroeDirectory()
    {
        KuroePaths paths = KuroePaths.At(FixedTestRoot.Of("kuroe-paths-tests"));
        string kuroe = Path.Combine(paths.WorkingDirectory, ".kuroe");

        Assert.Equal(Path.Combine(kuroe, "config"), paths.ConfigDirectory);
        Assert.Equal(Path.Combine(kuroe, "tasks"), paths.TasksDirectory);
        Assert.Equal(Path.Combine(kuroe, "tasks", ".records"), paths.RecordsDirectory);
        Assert.Equal(Path.Combine(kuroe, "assistant"), paths.AssistantDirectory);
        Assert.Equal(Path.Combine(kuroe, "assistant", "records"), paths.AssistantRecordsDirectory);
        Assert.Equal(Path.Combine(paths.ConfigDirectory, "settings.json"), paths.UserSettingsFile);
        Assert.Equal(Path.Combine(paths.ConfigDirectory, "catalog.json"), paths.CatalogFile);
        Assert.Equal(Path.Combine(paths.ConfigDirectory, "hostStartInputs.json"), paths.HostStartInputsFile);
        Assert.Equal(Path.Combine(kuroe, "logs"), paths.LogsDirectory);
        Assert.Equal(Path.Combine(kuroe, "logs", "server.log"), paths.ServerLogFile);
        Assert.NotEqual(paths.RecordsDirectory, paths.AssistantRecordsDirectory);
    }

    [Fact(DisplayName = "非法路径被拒绝")]
    public void InvalidPathIsRejected()
    {
        ErrorOr<KuroePaths> result = KuroePaths.Resolve("bad\u0000path");

        result.AssertErrorCode(ErrorCodes.WorkDirectoryInvalid);
        Assert.Contains("不是合法路径", result.FirstError.Description);
    }
}