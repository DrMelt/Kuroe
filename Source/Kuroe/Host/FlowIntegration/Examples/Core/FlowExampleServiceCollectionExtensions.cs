using ErrorOr;
using Kuroe.Flow.Library;
using Kuroe.Host.Composition;
using Kuroe.Host.FlowIntegration.HostInputs;
using Microsoft.Extensions.DependencyInjection;

namespace Kuroe.Host.FlowIntegration.Examples;

/// <summary>内置流程示例的装配入口。</summary>
public static class FlowExampleServiceCollectionExtensions
{
    /// <summary>注册内置示例目录与安装服务，需在流程库装配之后调用。</summary>
    public static ErrorOr<Success> AddKuroeFlowExamples(
        this IServiceCollection services,
        KuroeComposition composition)
    {
        services.AddSingleton<IFlowExamples>(provider => new FlowExamples(
            provider.GetRequiredService<IFlowLibrary>(),
            provider.GetRequiredService<IHostStartInputsFile>(),
            composition.Paths.ConfigDirectory,
            composition.Files,
            FlowExampleCatalog.All));

        return Result.Success;
    }
}