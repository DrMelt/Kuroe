using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Platform.CatalogModel;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>模型目录的状态查询工具。只读，凭据不交给模型。</summary>
public sealed class CatalogKuroeInfoTool
{
    private readonly ICatalogView _catalog;

    /// <summary>查看模型目录的函数定义。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("KuroeInfo/GetCatalog"),
        "查看模型目录：提供商（端点与凭据是否已设置）、已注册模型的本地名与提供商模型名、当前选中模型。",
        ToolInputSchema.Empty,
        KuroeInfoToolJson.Default.CatalogData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用模型目录的只读视图建立工具。</summary>
    public CatalogKuroeInfoTool(ICatalogView catalog)
    {
        _catalog = catalog;
        Function = ToolFunction.Bind(Definition, Describe);
    }

    /// <summary>目录的结构化概况。</summary>
    private ErrorOr<ToolPayload> Describe()
    {
        CatalogSummary summary = _catalog.Read();

        return ToolDataJson.Payload(
            new CatalogData(
                [
                    .. summary.Providers.Select(provider => new CatalogProviderData(
                        provider.Name,
                        provider.Endpoint,
                        provider.CredentialSet)),
                ],
                [
                    .. summary.Models.Select(model => new CatalogModelData(
                        model.Name,
                        model.Provider,
                        model.ProviderModelName)),
                ],
                summary.CurrentModel),
            KuroeInfoToolJson.Default.CatalogData);
    }
}
