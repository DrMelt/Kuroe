using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm.Tool;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Assistant;
using Kuroe.Host.Composition;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.Platform;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Kuroe.Integration.Tests.Hosting;

/// <summary>内置工具面的装配：各工具源在核心装配里注册后进入工具集。</summary>
public sealed class ToolFaceTests
{
    private static readonly string Root = FixedTestRoot.Of("integration-tool-face");

    [Fact(DisplayName = "文件工具加入工具面")]
    public void FileToolsJoinTheToolFace()
    {
        using ServiceProvider provider = Services();

        ToolSet tools = provider.GetRequiredService<ToolSet>();

        Assert.Contains(new ToolName("ReadFile"), tools.Names);
        Assert.Contains(new ToolName("ListDirectory"), tools.Names);
        Assert.Contains(new ToolName("WriteFile"), tools.Names);
        Assert.Contains(new ToolName("MoveFile"), tools.Names);
        Assert.Contains(new ToolName("DeleteFile"), tools.Names);
        Assert.Contains(new ToolName("GetFileInfo"), tools.Names);
    }

    [Fact(DisplayName = "源码工具加入工具面")]
    public void SourceToolsJoinTheToolFace()
    {
        using ServiceProvider provider = Services();

        ToolSet tools = provider.GetRequiredService<ToolSet>();

        Assert.Contains(new ToolName("ListSourceDirectory"), tools.Names);
        Assert.Contains(new ToolName("ReadSourceFile"), tools.Names);
    }

    [Fact(DisplayName = "信息工具加入工具面")]
    public void InformationToolsJoinTheToolFace()
    {
        using ServiceProvider provider = Services();

        ToolSet tools = provider.GetRequiredService<ToolSet>();

        Assert.Contains(new ToolName("ListTasks"), tools.Names);
        Assert.Contains(new ToolName("GetCatalog"), tools.Names);
        Assert.Contains(new ToolName("ListFlows"), tools.Names);
        Assert.Contains(new ToolName("GetConfig"), tools.Names);
        Assert.Contains(new ToolName("GetToolSchema"), tools.Names);
        Assert.Contains(new ToolName("ListAvailableTools"), tools.Names);
    }

    [Fact(DisplayName = "工具面附加路径必须指向已注册工具")]
    public void ToolFaceAdditionsMustReferenceRegisteredTools()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        ErrorOr<KuroeComposition> composition = services.AddKuroeComposition(
            KuroePaths.At(Root),
            TestEnvironment.Options(new InMemoryWorkspaceFiles(), new InMemoryTaskLeaseStores()));
        Assert.False(composition.IsError, composition.ErrorsText());

        ErrorOr<Success> added = composition.Value.AddToolFaceAdditions([new ToolPath("missing/Tool")]);

        added.AssertError(
            ErrorCodes.ToolFace,
            "工具面附加路径 missing/Tool 不在已注册工具定义中。");
    }

    /// <summary>在内存工作区里装配整套服务，用于工具面装配断言。</summary>
    private static ServiceProvider Services()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        ErrorOr<KuroeComposition> composition = services.AddKuroeComposition(
            KuroePaths.At(Root),
            TestEnvironment.Options(new InMemoryWorkspaceFiles(), new InMemoryTaskLeaseStores()));
        Assert.False(composition.IsError, composition.ErrorsText());

        ErrorOr<Success> assistant = services.AddKuroeAssistant(composition.Value, Path.Combine(Root, "source"));
        Assert.False(assistant.IsError, assistant.ErrorsText());

        return services.BuildServiceProvider();
    }
}
