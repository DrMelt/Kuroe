using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Platform.Catalogs;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo.Tests;

/// <summary>目录查询工具：空目录提示、提供商与模型的清单和当前选择。</summary>
public sealed class CatalogKuroeInfoToolTests
{
    [Fact(DisplayName = "空目录打印注册提示")]
    public void Empty_catalog_prints_the_registration_hints()
    {
        CatalogKuroeInfoTool tool = new(new FakeCatalog(new CatalogSummary([], [], null)));

        JsonElement data = Data(tool);

        Assert.Empty(data.GetProperty("providers").EnumerateArray());
        Assert.Empty(data.GetProperty("models").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("currentModel").ValueKind);
    }

    [Fact(DisplayName = "目录列出提供方模型与当前选择")]
    public void Catalog_lists_providers_models_and_the_current_selection()
    {
        CatalogKuroeInfoTool tool = new(new FakeCatalog(new CatalogSummary(
            [new ProviderInfo("test", "https://example.invalid/v1", true)],
            [new ModelInfo("fake", "test", "fake-upstream")],
            "fake")));

        JsonElement data = Data(tool);

        JsonElement provider = Assert.Single(data.GetProperty("providers").EnumerateArray());
        Assert.Equal("test", provider.GetProperty("name").GetString());
        Assert.Equal("https://example.invalid/v1", provider.GetProperty("endpoint").GetString());
        Assert.True(provider.GetProperty("credentialSet").GetBoolean());
        JsonElement model = Assert.Single(data.GetProperty("models").EnumerateArray());
        Assert.Equal("fake", model.GetProperty("name").GetString());
        Assert.Equal("test", model.GetProperty("provider").GetString());
        Assert.Equal("fake-upstream", model.GetProperty("providerModelName").GetString());
        Assert.Equal("fake", data.GetProperty("currentModel").GetString());
    }

    private static JsonElement Data(CatalogKuroeInfoTool tool) =>
        Assert.Single(tool.Functions).Invoke(new ToolCallArguments(new Dictionary<string, object?>())).Value.Data;

    private sealed class FakeCatalog(CatalogSummary summary) : ICatalogView
    {
        public CatalogSummary Read() => summary;
    }
}
