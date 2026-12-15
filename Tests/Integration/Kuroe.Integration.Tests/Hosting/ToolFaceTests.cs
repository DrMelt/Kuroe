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
public sealed class ToolFaceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N"));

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
        Assert.Contains(new ToolName("ListTools"), tools.Names);
        Assert.Contains(new ToolName("GetToolSchema"), tools.Names);
    }

    [Fact(DisplayName = "工具面附加路径必须指向已注册工具")]
    public void ToolFaceAdditionsMustReferenceRegisteredTools()
    {
        Directory.CreateDirectory(_root);
        var services = new ServiceCollection();
        services.AddLogging();
        ErrorOr<KuroeComposition> composition = services.AddKuroeComposition(KuroePaths.At(_root), TestEnvironment.Options);
        Assert.False(composition.IsError, composition.ErrorsText());

        ErrorOr<Success> added = composition.Value.AddToolFaceAdditions([new ToolPath("missing/Tool")]);

        Assert.True(added.IsError);
        Assert.Contains(added.ErrorsOrEmptyList, error => error.Code == ErrorCodes.ToolFace);
    }

    /// <summary>在临时工作目录里装配整套服务，用于工具面装配断言。</summary>
    private ServiceProvider Services()
    {
        Directory.CreateDirectory(_root);
        var services = new ServiceCollection();
        services.AddLogging();

        ErrorOr<KuroeComposition> composition = services.AddKuroeComposition(KuroePaths.At(_root), TestEnvironment.Options);
        Assert.False(composition.IsError, composition.ErrorsText());

        ErrorOr<Success> assistant = services.AddKuroeAssistant(composition.Value, Path.Combine(_root, "source"));
        Assert.False(assistant.IsError, assistant.ErrorsText());

        return services.BuildServiceProvider();
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // 临时目录可能已被清理或占用，收尾不再上报
        }
    }
}