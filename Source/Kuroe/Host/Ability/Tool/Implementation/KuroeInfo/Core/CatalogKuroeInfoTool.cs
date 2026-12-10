using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Platform.Catalogs;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>模型目录的状态查询工具。只读，凭据不交给模型。</summary>
public sealed class CatalogKuroeInfoTool : ITool
{
    private readonly ICatalogView _catalog;

    /// <summary>查看模型目录的函数定义。</summary>
    private static readonly ToolDefinition GetCatalog = ToolDefinition.WithData(
        new ToolPath("KuroeInfo/GetCatalog"),
        "查看模型目录：提供商（端点与凭据是否已设置）、已注册模型的本地名与提供商模型名、当前选中模型。",
        ToolInputSchema.Empty,
        KuroeInfoToolJson.Default.CatalogData);

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>用模型目录的只读视图建立载体。</summary>
    public CatalogKuroeInfoTool(ICatalogView catalog)
    {
        _catalog = catalog;
        Functions = [GetCatalog.BindData(Describe)];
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
