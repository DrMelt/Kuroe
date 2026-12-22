using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.FlowDescription.Compilation.Contract;
using Kuroe.Maf.Compilation;
using Kuroe.Maf.Compilation.Contract;
using Kuroe.Maf.Definition;
using Kuroe.Maf.Control;
using Kuroe.Maf.Persistence;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Microsoft.Extensions.DependencyInjection;

namespace Kuroe.Host.FlowIntegration.Maf;

/// <summary>MAF 流程的装配入口。宿主在核心装配之上调用，流程实现与存档编解码一并注册。
/// 执行报告解码器由完整流程装配入口统一注册与校验，单独装配 MAF 不注册解码器。</summary>
public static class MafServiceCollectionExtensions
{
    /// <summary>按给定流程定义注册 MAF 流程实现、流程记录编解码与流程模板目录登记。</summary>
    public static IServiceCollection AddKuroeMafFlows(
        this IServiceCollection services,
        IFlowTemplateRegistrar registrar,
        params MafFlowDefinition[] flows) =>
        services.AddKuroeMafFlows(registrar, new MafFlowCatalog(flows));

    /// <summary>按流程描述装配 MAF 流程，装配入口与现成定义使用同一套注册。</summary>
    public static ErrorOr<Success> AddKuroeMafFlows(
        this IServiceCollection services,
        IFlowTemplateRegistrar registrar,
        IFlowSemanticCompiler compiler,
        IMafNodeExecutions executions,
        FlowDescriptionSet document,
        Func<IServiceProvider, string?>? currentModel = null,
        IHostStartInputs? hostStartInputs = null,
        IHostTaskStart? hostTaskStart = null)
    {
        ErrorOr<MafDocumentFlowSource> source = MafDocumentFlowSource.Create(
            new MafFlowAssembler(compiler, executions),
            document);
        if (source.IsError)
        {
            return source.ErrorsOrEmptyList;
        }

        services.AddKuroeMafFlows(registrar, source.Value, currentModel, hostStartInputs, hostTaskStart);

        return Result.Success;
    }

    /// <summary>按给定流程定义来源注册 MAF 流程实现、流程记录编解码与流程模板目录登记。</summary>
    public static IServiceCollection AddKuroeMafFlows(
        this IServiceCollection services,
        IFlowTemplateRegistrar registrar,
        IMafFlowSource flows,
        Func<IServiceProvider, string?>? currentModel = null,
        IHostStartInputs? hostStartInputs = null,
        IHostTaskStart? hostTaskStart = null)
    {
        IFlowTemplateSource templates = new MafFlowTemplates(flows, hostModel: currentModel is not null);
        if (hostStartInputs is not null)
        {
            templates = new MafHostTemplates(templates, hostStartInputs);
        }

        registrar.Register(templates);
        services.AddSingleton<ICheckpointIdSource, GuidCheckpointIdSource>();
        services.AddSingleton(flows);
        services.AddSingleton(templates);
        services.AddSingleton(sp =>
        {
            IFlowSubmission submission = new MafFlowSubmission(
                flows,
                sp.GetRequiredService<ITaskExecutionGateway>(),
                currentModel is null ? null : () => currentModel(sp));
            IHostTaskStart? taskStart = hostTaskStart ?? sp.GetService<IHostTaskStart>();
            if (hostStartInputs is not null && taskStart is not null)
            {
                submission = new MafHostSubmission(submission, flows, hostStartInputs, taskStart);
            }

            return new FlowProvider(
                new MafFlowIdentity(flows),
                submission,
                null,
                new MafFlowControlFactory(
                    sp.GetRequiredService<ITaskExecutionGateway>(),
                    sp.GetRequiredService<ICheckpointIdSource>()),
                new MafFlowPresentation(),
                new MafFlowRecordSource());
        });
        services.AddSingleton<IFlowRecordCodec, MafFlowRecordCodec>();

        return services;
    }
}