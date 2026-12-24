using Kuroe.Application.Contract;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Application.Tests;

/// <summary>代码接口的工作目录布局与核心存储位置一致：两份路径规则不能各自漂移。</summary>
public sealed class WorkspaceLayoutTests
{
    [Fact(DisplayName = "代码接口布局与核心路径逐项一致")]
    public void WorkspaceLayoutMatchesCorePaths()
    {
        string root = FixedTestRoot.Of("workspace-layout-tests");
        KuroeWorkspaceLayout layout = KuroeWorkspaces.At(root);
        KuroePaths core = KuroePaths.At(root);

        Assert.Equal(layout.WorkingDirectory, core.WorkingDirectory);
        Assert.Equal(layout.ConfigDirectory, core.ConfigDirectory);
        Assert.Equal(layout.TasksDirectory, core.TasksDirectory);
        Assert.Equal(layout.RecordsDirectory, core.RecordsDirectory);
        Assert.Equal(layout.AssistantDirectory, core.AssistantDirectory);
        Assert.Equal(layout.AssistantRecordsDirectory, core.AssistantRecordsDirectory);
        Assert.Equal(layout.UserSettingsFile, core.UserSettingsFile);
        Assert.Equal(layout.CatalogFile, core.CatalogFile);
        Assert.Equal(layout.HostStartInputsFile, core.HostStartInputsFile);
    }
}
