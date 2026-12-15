using ApiHub.Contract.Models;
using ErrorOr;
using Kuroe.Console.PortContract;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Host.Platform.CatalogModel;
using Kuroe.Host.Platform.Configuration;

namespace Kuroe.Console;

/// <summary>目录端口的实现：查询与增删改委托宿主的目录服务，选择与取消选择委托模型服务，
/// 导出与导入也原样转交宿主。凭据原文只在这一层进出，视图只报是否已设置与是否为占位符。
/// 只在会话装配处接线。</summary>
/// <param name="catalog">宿主的提供商与模型目录。</param>
/// <param name="models">宿主的当前模型选择。</param>
internal sealed class TuiCatalogPort(CatalogService catalog, ModelService models) : ICatalogPort
{
    /// <inheritdoc/>
    public CatalogView Read()
    {
        CatalogContents contents = catalog.Snapshot();

        return new CatalogView(
            [.. contents.Providers.Select(provider => new ProviderEntry(
                provider.ProviderName.Value,
                provider.BaseAddress.Address.ToString(),
                CatalogService.IsPlaceholder(provider.ApiKey)))],
            [.. contents.Models.Select(model => new ModelEntry(
                model.ModelName.Value,
                model.ProviderName.Value,
                model.ProviderModelName.Value,
                model.ModelName.Equals(models.Current)))],
            models.Current?.Value);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> AddProvider(string name, string endpoint, string credential) =>
        catalog.AddProvider(name, endpoint, credential);

    /// <inheritdoc/>
    public ErrorOr<Success> SetProviderKey(string provider, string credential) =>
        catalog.SetProviderKey(provider, credential);

    /// <inheritdoc/>
    public ErrorOr<Success> RemoveProvider(string provider) => catalog.RemoveProvider(provider);

    /// <inheritdoc/>
    public ErrorOr<Success> AddModel(string model, string provider, string providerModel) =>
        catalog.AddModel(model, provider, providerModel);

    /// <inheritdoc/>
    public ErrorOr<ModelSelectionView> SelectModel(string model)
    {
        ErrorOr<ModelName> name = ModelName.Create(model);
        if (name.IsError)
        {
            return name.ErrorsOrEmptyList;
        }

        ErrorOr<ModelSelection> selected = models.Select(name.Value);

        return selected.IsError
            ? selected.ErrorsOrEmptyList
            : new ModelSelectionView(selected.Value.Changed, Effect(selected.Value.Effect));
    }

    /// <inheritdoc/>
    public ErrorOr<ModelSelectionView> UnselectModel()
    {
        ErrorOr<ModelSelection> unselected = models.Unselect();

        return unselected.IsError
            ? unselected.ErrorsOrEmptyList
            : new ModelSelectionView(unselected.Value.Changed, Effect(unselected.Value.Effect));
    }

    /// <inheritdoc/>
    public ErrorOr<ModelRemovalView> RemoveModel(string model)
    {
        ErrorOr<ModelName> name = ModelName.Create(model);
        if (name.IsError)
        {
            return name.ErrorsOrEmptyList;
        }

        ErrorOr<ModelRemoval> removed = models.Remove(name.Value);

        return removed.IsError
            ? removed.ErrorsOrEmptyList
            : new ModelRemovalView(Effect(removed.Value.Effect), removed.Value.Failures);
    }

    /// <inheritdoc/>
    public ErrorOr<string> Export(string target) => catalog.Export(target);

    /// <inheritdoc/>
    public ErrorOr<CatalogImportView> Import(string source)
    {
        ErrorOr<CatalogMerge> imported = catalog.Import(source);

        return imported.IsError
            ? imported.ErrorsOrEmptyList
            : new CatalogImportView(
                imported.Value.Source,
                imported.Value.Notes,
                imported.Value.PlaceholderProviders);
    }

    /// <summary>改动影响转视图。</summary>
    private static ChangeEffectView Effect(SettingsEffect effect) =>
        new(effect.RequiresRestart, effect.InvalidatesHistory, effect.AffectsNewDialogueSessions);
}