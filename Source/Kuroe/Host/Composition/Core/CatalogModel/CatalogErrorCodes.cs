namespace Kuroe.Host.Composition.CatalogModel;

/// <summary>模型与提供商目录的错误码，与目录库给出的错误码一致。</summary>
public static class CatalogErrorCodes
{
    /// <summary>模型未在目录注册。</summary>
    public const string ModelNotFound = "Catalog.ModelNotFound";

    /// <summary>提供商未在目录注册。</summary>
    public const string ProviderNotFound = "Catalog.ProviderNotFound";

    /// <summary>目录里已有同名提供商。</summary>
    public const string ProviderAlreadyExists = "Catalog.ProviderAlreadyExists";

    /// <summary>提供商仍被模型引用，不能删除。</summary>
    public const string ProviderInUse = "Catalog.ProviderInUse";
}
