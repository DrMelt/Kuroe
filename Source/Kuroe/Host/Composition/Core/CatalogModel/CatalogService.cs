using Kuroe.Host.Ability.Runner.Contract;
using ApiHub.Catalogs;
using ApiHub.Contract.Catalogs;
using ApiHub.Contract.Models;
using ErrorOr;
using Kuroe.Host.Composition.CatalogModel.FileSystem;
using Kuroe.Host.Platform.CatalogModel;

namespace Kuroe.Host.Composition.CatalogModel;

/// <summary>运行期的提供商与模型目录。改动在锁内基于副本进行，落盘成功后才换快照。</summary>
public sealed class CatalogService : IModelAccess
{
    /// <summary>导出时替代凭据原文的占位文本，导入后需要替换为真实凭据。</summary>
    internal const string PlaceholderApiKey = "***";

    private static readonly ApiKey MaskedApiKey = ApiKey.Create(PlaceholderApiKey).Value;

    /// <summary>凭据是否为导出时的占位文本。</summary>
    public static bool IsPlaceholder(ApiKey apiKey) => apiKey.Value == PlaceholderApiKey;

    private readonly CatalogStore _store;
    private readonly Lock _gate = new();
    private Catalog _catalog;

    private CatalogService(CatalogStore store, CatalogContents contents)
    {
        _store = store;
        _catalog = new Catalog(contents);
    }

    /// <summary>从目录文件装配目录。</summary>
    internal static ErrorOr<CatalogService> Create(CatalogStore store)
    {
        ErrorOr<CatalogContents> loaded = store.Load();

        return loaded.IsError ? loaded.ErrorsOrEmptyList : new CatalogService(store, loaded.Value);
    }

    /// <summary>目录当前快照。</summary>
    public CatalogContents Snapshot()
    {
        lock (_gate)
        {
            return _catalog.Contents;
        }
    }

    /// <summary>模型是否已在目录中注册。</summary>
    internal bool HasModel(ModelName modelName)
    {
        lock (_gate)
        {
            return _catalog.FindModel(modelName) is not null;
        }
    }

    /// <summary>按模型名解析接入信息，模型未注册时返回错误。</summary>
    internal ErrorOr<ModelConnection> Connect(ModelName modelName)
    {
        lock (_gate)
        {
            ModelConnection? connection = _catalog.FindModelConnection(modelName);
            if (connection is not null)
            {
                return connection;
            }

            return [CatalogErrors.ModelNotFound(modelName)];
        }
    }

    /// <summary>模型可接入时成功，否则给出接入信息解析的错误。</summary>
    internal ErrorOr<Success> Check(ModelName modelName)
    {
        ErrorOr<ModelConnection> connection = Connect(modelName);

        return connection.IsError ? connection.ErrorsOrEmptyList : Result.Success;
    }

    ErrorOr<ModelConnection> IModelAccess.Connect(ModelName model) => Connect(model);

    ErrorOr<Success> IModelAccess.Check(ModelName model) => Check(model);

    /// <summary>新增提供商，失败时一次给出全部非法项。</summary>
    public ErrorOr<Success> AddProvider(string name, string baseAddress, string apiKey)
    {
        ErrorOr<(ProviderName Provider, ProviderEndpoint Endpoint, ApiKey Key)> parsed =
            CatalogValues.Provider(name, baseAddress, apiKey);
        if (parsed.IsError)
        {
            return parsed.ErrorsOrEmptyList;
        }

        (ProviderName provider, ProviderEndpoint endpoint, ApiKey key) = parsed.Value;

        return Mutate(catalog => catalog.AddProvider(ProviderDefinition.Create(provider, endpoint, key)));
    }

    /// <summary>更换提供商凭据，提供商不存在时返回错误。</summary>
    public ErrorOr<Success> SetProviderKey(string name, string apiKey)
    {
        ErrorOr<(ProviderName Provider, ApiKey Key)> parsed = CatalogValues.ProviderKey(name, apiKey);
        if (parsed.IsError)
        {
            return parsed.ErrorsOrEmptyList;
        }

        (ProviderName provider, ApiKey key) = parsed.Value;

        return Mutate(catalog =>
        {
            ProviderDefinition? existing = catalog.FindProvider(provider);
            if (existing is null)
            {
                return [CatalogErrors.ProviderNotFound(provider)];
            }

            return catalog.ReplaceProvider(existing with { ApiKey = key });
        });
    }

    /// <summary>删除提供商，仍被模型引用时由目录拒绝。</summary>
    public ErrorOr<Success> RemoveProvider(string name)
    {
        ErrorOr<ProviderName> providerName = ProviderName.Create(name);

        return providerName.IsError
            ? providerName.ErrorsOrEmptyList
            : Mutate(catalog => catalog.RemoveProvider(providerName.Value));
    }

    /// <summary>把模型注册到提供商，提供商不存在时返回错误。提供商模型名留空时取本地模型名。</summary>
    public ErrorOr<Success> AddModel(string modelName, string providerName, string providerModelName)
    {
        ErrorOr<(ModelName Model, ProviderName Provider, ProviderModelName ProviderModel)> parsed =
            CatalogValues.Model(modelName.Trim(), providerName.Trim(), providerModelName.Trim());

        return parsed.IsError
            ? parsed.ErrorsOrEmptyList
            : AddModel(parsed.Value.Model, parsed.Value.Provider, parsed.Value.ProviderModel);
    }

    /// <summary>把模型注册到提供商，提供商不存在时返回错误。</summary>
    public ErrorOr<Success> AddModel(
        ModelName modelName,
        ProviderName providerName,
        ProviderModelName providerModelName) =>
        Mutate(catalog => catalog.AddModel(
            ModelDefinition.Create(modelName, providerName, providerModelName)));

    /// <summary>从目录注销模型。注销当前选中模型时的取消选择由 <see cref="ModelService"/> 负责。</summary>
    internal ErrorOr<Success> RemoveModel(ModelName modelName) =>
        Mutate(catalog => catalog.RemoveModel(modelName));

    /// <summary>把文件参数解析为绝对路径，相对参数按工作目录解析。</summary>
    private ErrorOr<string> ResolveFile(string path)
    {
        try
        {
            return Path.GetFullPath(path, _store.BaseDirectory);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            return [CatalogFileErrors.InvalidPath(path, ex.Message)];
        }
    }

    /// <summary>导出脱敏目录，凭据替换为占位文本，返回写入的绝对路径。</summary>
    public ErrorOr<string> Export(string target)
    {
        ErrorOr<string> resolved = ResolveFile(target);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        string path = resolved.Value;
        if (_store.IsCatalogFile(path))
        {
            return [CatalogFileErrors.OverwritesCatalog(path)];
        }

        lock (_gate)
        {
            ErrorOr<CatalogContents> masked = CatalogContents.Create(
                [.. _catalog.Providers.Select(provider => provider with { ApiKey = MaskedApiKey })],
                [.. _catalog.Models]);

            if (masked.IsError)
            {
                return masked.ErrorsOrEmptyList;
            }

            ErrorOr<Success> written = _store.Write(path, masked.Value);

            return written.IsError ? written.ErrorsOrEmptyList : path;
        }
    }

    /// <summary>合并导入：逐条添加，冲突跳过并汇总为说明，已有条目不受影响。</summary>
    public ErrorOr<CatalogMerge> Import(string source)
    {
        ErrorOr<string> resolved = ResolveFile(source);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        string path = resolved.Value;
        ErrorOr<CatalogContents> parsed = _store.Read(path);
        if (parsed.IsError)
        {
            return parsed.ErrorsOrEmptyList;
        }

        List<CatalogMergeRejection> rejections = [];
        List<string> placeholders = [];
        ErrorOr<Success> merged = Mutate(catalog =>
        {
            foreach (ProviderDefinition provider in parsed.Value.Providers)
            {
                ErrorOr<Success> added = catalog.AddProvider(provider);
                if (added.IsError)
                {
                    rejections.Add(new CatalogMergeRejection(
                        CatalogMergeItemKind.Provider,
                        provider.ProviderName.Value,
                        added.FirstError));
                }
            }

            foreach (ModelDefinition model in parsed.Value.Models)
            {
                ErrorOr<Success> added = catalog.AddModel(model);
                if (added.IsError)
                {
                    rejections.Add(new CatalogMergeRejection(
                        CatalogMergeItemKind.Model,
                        model.ModelName.Value,
                        added.FirstError));
                }
            }

            placeholders.AddRange(catalog.Providers
                .Where(provider => IsPlaceholder(provider.ApiKey))
                .Select(provider => provider.ProviderName.Value));

            return Result.Success;
        });

        return merged.IsError
            ? merged.ErrorsOrEmptyList
            : new CatalogMerge(path, rejections, placeholders);
    }

    private ErrorOr<Success> Mutate(Func<Catalog, ErrorOr<Success>> mutate)
    {
        lock (_gate)
        {
            Catalog candidate = new(_catalog.Contents);

            ErrorOr<Success> changed = mutate(candidate);
            if (changed.IsError)
            {
                return changed.ErrorsOrEmptyList;
            }

            ErrorOr<Success> saved = _store.Save(candidate.Contents);
            if (saved.IsError)
            {
                return saved.ErrorsOrEmptyList;
            }

            _catalog = candidate;

            return Result.Success;
        }
    }
}
