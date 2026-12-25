using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>目录层级的页面构建：目录页、添加提供商页与提供商详情。只负责这一层级的段、命令与下级页。</summary>
/// <param name="catalog">模型与提供商目录的端口。</param>
public sealed class CatalogPage(IClientCatalog catalog)
{
    /// <summary>按页面路径取目录层级的一页。</summary>
    /// <param name="keys">页面路径的层级键。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task<PageDocument> ReadAsync(
        IReadOnlyList<string> keys,
        CancellationToken cancellationToken = default)
    {
        if (keys.Count == 2)
        {
            return await OverviewAsync(cancellationToken).ConfigureAwait(false);
        }

        if (keys[2] == PageKeys.AddProvider)
        {
            return AddProvider();
        }

        return PageKeys.RestOf(keys[2], PageKeys.ProviderPrefix) is { Length: > 0 } provider
            ? await DetailAsync(provider, cancellationToken).ConfigureAwait(false)
            : PageFallbacks.Missing();
    }

    /// <summary>目录页：当前模型进字段段，提供商与模型各一张表；提供商行打开该提供商的详情，
    /// 模型行直接选择该模型，清单为空时表内给一行提示。</summary>
    private async Task<PageDocument> OverviewAsync(CancellationToken cancellationToken)
    {
        ErrorOr<CatalogView> read = await catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (read.IsError)
        {
            return PageFallbacks.Failure(read.ErrorsOrEmptyList);
        }

        CatalogView view = read.Value;
        IReadOnlyList<PageDescriptor> children = Children(view);
        PageTable providers = CatalogLines.ProviderTable(view);
        PageTable providerTable = providers with
        {
            Rows = [.. providers.Rows.Select((row, index) => index < children.Count
                ? row with { Action = PageRowAction.Open(children[index]) }
                : row)],
        };
        PageTable models = CatalogLines.ModelTable(view.Models);
        PageTable modelTable = models with
        {
            Rows = [.. models.Rows.Select((row, index) => index < view.Models.Count
                ? row with
                {
                    Action = PageRowAction.Run(new PageCommand(
                        PageCommandKind.SelectModel,
                        view.Models[index].Name)),
                }
                : row)],
        };

        return new PageDocument(new PageContent.BlockPage(
        [
            new PageSegment.Fields([CatalogLines.CurrentModelField(view)]) { Title = "当前状态" },
            new PageSegment.Table(providerTable)
            {
                Title = CatalogLines.ProviderTitle(view.Providers.Count),
                ScrollsWithRegion = true,
            },
            new PageSegment.Table(modelTable)
            {
                Title = CatalogLines.ModelTitle(view.Models.Count),
                ScrollsWithRegion = true,
            },
        ]))
        {
            Commands =
            [
                PageCommand.AddProvider,
                PageCommand.SelectModel,
                PageCommand.RemoveModel,
                PageCommand.ExportCatalog,
                PageCommand.ImportCatalog,
            ],
            Children = children,
        };
    }

    /// <summary>添加提供商页：名称、端点与凭据进正文表单，提交后回到目录页。</summary>
    private static PageDocument AddProvider() =>
        new(new PageContent.FormPage(
            [],
            new PageForm(
                PageKeys.AddProvider,
                CatalogLines.AddProviderFormTitle,
                [
                    new FormField(CommandLabels.ProviderNameTitle),
                    new FormField(CommandLabels.ProviderEndpointTitle),
                    new FormField(CommandLabels.ProviderKeyTitle, Secret: true),
                ],
                PageCommand.SubmitProvider,
                CatalogLines.AddProviderHint)))
        {
            Commands = [PageCommand.SubmitProvider],
            Name = PageNames.AddProvider,
        };

    /// <summary>提供商详情：提供商字段段与属于它的模型表，命令限定到该提供商。</summary>
    private async Task<PageDocument> DetailAsync(string name, CancellationToken cancellationToken)
    {
        ErrorOr<CatalogView> read = await catalog.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (read.IsError)
        {
            return PageFallbacks.Failure(read.ErrorsOrEmptyList);
        }

        CatalogView view = read.Value;
        ProviderEntry? provider = view.Providers.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, name, StringComparison.Ordinal));
        if (provider is null)
        {
            return PageFallbacks.Missing();
        }

        IReadOnlyList<ModelEntry> models =
            [.. view.Models.Where(model => string.Equals(model.Provider, name, StringComparison.Ordinal))];
        PageTable modelTableSource = CatalogLines.ModelTable(models);
        PageTable modelTable = modelTableSource with
        {
            Rows = [.. modelTableSource.Rows.Select((row, index) => index < models.Count
                ? row with
                {
                    Action = PageRowAction.Run(new PageCommand(
                        PageCommandKind.SelectModel,
                        models[index].Name)),
                }
                : row)],
        };

        return new PageDocument(new PageContent.BlockPage(
        [
            new PageSegment.Fields(CatalogLines.ProviderFields(provider)) { Title = "提供商" },
            new PageSegment.Table(modelTable)
            {
                Title = CatalogLines.ModelTitle(models.Count),
                ScrollsWithRegion = true,
            },
        ]))
        {
            Commands =
            [
                new PageCommand(PageCommandKind.SetProviderKey, provider.Name),
                new PageCommand(PageCommandKind.AddModel, provider.Name),
                new PageCommand(PageCommandKind.RemoveModel, provider.Name),
                new PageCommand(PageCommandKind.RemoveProvider, provider.Name),
            ],
            Name = provider.Name,
        };
    }

    /// <summary>目录页给出的下级页：每个提供商详情页。</summary>
    private static IReadOnlyList<PageDescriptor> Children(CatalogView view) =>
    [
        .. view.Providers.Select(provider => new PageDescriptor(
            PageKeys.Provider(provider.Name),
            provider.Name,
            [])),
    ];
}
