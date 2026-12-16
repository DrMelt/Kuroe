using ApiHub.Contract.Models;
using ErrorOr;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Host.Composition.CatalogModel.FileSystem;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.Platform.CatalogModel;
using Kuroe.Host.Composition.Tests.Support;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Composition.Tests.CatalogModel;

/// <summary>目录的增删、凭据更换、脱敏导出与合并导入。</summary>
public sealed class CatalogTests
{
    [Fact(DisplayName = "添加模型注册为可选")]
    public void AddModelRegistersItForSelection()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();

        fixture.Catalog.AddModel(
            ModelName.Create("m2").Value,
            ProviderName.Create("test").Value,
            ProviderModelName.Create("m2").Value).ThrowIfError();

        Assert.True(fixture.Models.IsRegistered(ModelName.Create("m2").Value));
        fixture.Models.Select(ModelName.Create("m2").Value).ThrowIfError();
        Assert.Equal("m2", fixture.Models.Current?.Value);
    }

    [Fact(DisplayName = "添加模型接受同一提供方模型名用于另一提供方")]
    public void AddModelAcceptsTheSameProviderModelNameForAnotherProvider()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();
        fixture.Catalog.AddProvider("other", "https://example.invalid/v2", "k2").ThrowIfError();

        fixture.Catalog.AddModel("fake-other", "other", "fake").ThrowIfError();

        IReadOnlyList<ModelDefinition> models = fixture.Catalog.Snapshot().Models;
        Assert.Equal(2, models.Count);
        Assert.Contains(models, model =>
            model.ModelName.Value == "fake-other" && model.ProviderModelName.Value == "fake");
    }

    [Fact(DisplayName = "没有提供方模型名时添加模型使用本地名")]
    public void AddModelWithoutAProviderModelNameUsesTheLocalName()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();
        fixture.Catalog.AddProvider("other", "https://example.invalid/v2", "k2").ThrowIfError();

        fixture.Catalog.AddModel("m2", "other", string.Empty).ThrowIfError();

        ModelDefinition model = fixture.Catalog.Snapshot().Models
            .Single(candidate => candidate.ModelName.Value == "m2");
        Assert.Equal("m2", model.ProviderModelName.Value);
    }

    [Fact(DisplayName = "旧目录缺少提供方模型名时读回本地名")]
    public void LegacyCatalogWithoutTheProviderModelNameReadsBackTheLocalName()
    {
        string root = FixedTestRoot.Of("catalog-tests");
        KuroePaths paths = KuroePaths.At(root);
        InMemoryWorkspaceFiles files = new();
        files.AddFile(paths.CatalogFile, """
            {
              "providers": [
                { "providerName": "test", "baseAddress": "https://example.invalid/v1", "apiKey": "key" }
              ],
              "models": [
                { "modelName": "legacy", "providerName": "test" }
              ]
            }
            """);

        CatalogService catalog = CatalogService.Create(new CatalogStore(paths.CatalogFile, root, files)).ThrowIfError();

        ModelDefinition model = Assert.Single(catalog.Snapshot().Models);
        Assert.Equal("legacy", model.ProviderModelName.Value);
    }

    [Fact(DisplayName = "重复提供方被拒绝")]
    public void DuplicateProviderIsRejected()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();

        ErrorOr<Success> added = fixture.Catalog.AddProvider("test", "https://example.invalid/v2", "k2");

        added.AssertErrorCode(CatalogErrorCodes.ProviderAlreadyExists);
    }

    [Fact(DisplayName = "仍被模型引用的提供方拒绝删除")]
    public void ProviderStillReferencedByAModelIsRefused()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();

        ErrorOr<Success> removed = fixture.Catalog.RemoveProvider("test");

        removed.AssertErrorCode(CatalogErrorCodes.ProviderInUse);
        Assert.Contains(fixture.Catalog.Snapshot().Providers,
            provider => provider.ProviderName.Value == "test");
    }

    [Fact(DisplayName = "未被引用的提供方可以删除")]
    public void UnreferencedProviderCanBeRemoved()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();
        fixture.Catalog.AddProvider("备用", "https://example.invalid/v2", "k2").ThrowIfError();

        fixture.Catalog.RemoveProvider("备用").ThrowIfError();

        Assert.DoesNotContain(fixture.Catalog.Snapshot().Providers,
            provider => provider.ProviderName.Value == "备用");
    }

    [Fact(DisplayName = "目录提供方密钥替换凭据")]
    public void ProviderKeyReplacesTheCredentials()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();

        fixture.Catalog.SetProviderKey("test", "新凭据").ThrowIfError();

        ProviderDefinition provider = fixture.Catalog.Snapshot().Providers
            .Single(candidate => candidate.ProviderName.Value == "test");
        Assert.Equal("新凭据", provider.ApiKey.Value);
    }

    [Fact(DisplayName = "导出掩码凭据导入合并凭据")]
    public void ExportMasksCredentialsAndImportMergesThem()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();
        string target = Path.Combine(fixture.Root, "catalog-meta.json");

        string exported = fixture.Catalog.Export(target).ThrowIfError();

        Assert.True(fixture.Files.FileExists(exported), $"{exported} 不存在。");
        string text = fixture.Files.ReadText(exported);
        Assert.Contains("***", text);

        ModelServiceFixture fresh = ModelServiceFixture.Create(seedCatalog: false);
        fresh.Files.AddFile(exported, fixture.Files.ReadText(exported));
        CatalogMerge merged = fresh.Catalog.Import(exported).ThrowIfError();

        Assert.Equal("test", Assert.Single(fresh.Catalog.Snapshot().Providers).ProviderName.Value);
        Assert.Empty(merged.Notes);

        string relative = fixture.Catalog.Export("meta.json").ThrowIfError();
        Assert.True(Path.IsPathRooted(relative));
        Assert.True(fixture.Files.FileExists(relative), $"{relative} 不存在。");
    }

    [Theory(DisplayName = "导出拒绝指向目录文件与非法路径的目标")]
    [InlineData("catalog", "CatalogFile.OverwritesCatalog", Label = "目标指向目录")]
    [InlineData("invalid", "CatalogFile.InvalidPath", Label = "目标路径非法")]
    public void InvalidExportTargetIsRejected(string target, string expected)
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();

        ErrorOr<string> exported = target == "catalog"
            ? fixture.Catalog.Export(KuroePaths.At(fixture.Root).CatalogFile)
            : fixture.Catalog.Export("bad\u0000path");

        exported.AssertErrorCode(expected);
    }

    [Fact(DisplayName = "目录文件保留模型请求选项")]
    public void CatalogFilePreservesModelRequestOptions()
    {
        string root = Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N"));
        KuroePaths paths = KuroePaths.At(root);
        InMemoryWorkspaceFiles files = new();
        files.AddFile(paths.CatalogFile, """
            {
              "providers": [
                { "providerName": "test", "baseAddress": "https://example.invalid/v1", "apiKey": "key" }
              ],
              "models": [
                {
                  "modelName": "m1",
                  "providerName": "test",
                  "requestOptions": {
                    "provider_field": true,
                    "tools": [ { "type": "provider_tool" } ]
                  }
                }
              ]
            }
            """);

        CatalogService catalog = CatalogService.Create(new CatalogStore(paths.CatalogFile, root, files)).ThrowIfError();
        ModelDefinition model = Assert.Single(catalog.Snapshot().Models);
        Assert.NotNull(model.RequestOptions);

        string exported = catalog.Export(Path.Combine(root, "exported.json")).ThrowIfError();
        string text = files.ReadText(exported);
        Assert.Contains("\"requestOptions\"", text);
        Assert.Contains("provider_field", text);
        Assert.Contains("provider_tool", text);
    }

    [Fact(DisplayName = "目录文件非法请求选项被拒绝")]
    public void CatalogFileRejectsInvalidModelRequestOptions()
    {
        string root = Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N"));
        KuroePaths paths = KuroePaths.At(root);
        InMemoryWorkspaceFiles files = new();
        files.AddFile(paths.CatalogFile, """
            {
              "providers": [
                { "providerName": "test", "baseAddress": "https://example.invalid/v1", "apiKey": "key" }
              ],
              "models": [
                {
                  "modelName": "m1",
                  "providerName": "test",
                  "requestOptions": { "model": "other" }
                }
              ]
            }
            """);

        ErrorOr<CatalogService> catalog = CatalogService.Create(new CatalogStore(paths.CatalogFile, root, files));

        Assert.True(catalog.IsError);
        Assert.Contains(catalog.ErrorsOrEmptyList, error => error.Code == "ModelRequestOptions.Invalid");
    }
}
