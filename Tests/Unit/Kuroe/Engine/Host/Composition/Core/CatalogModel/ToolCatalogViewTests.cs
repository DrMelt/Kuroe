using System.Text.Json;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Host.Composition.Tests.Support;
using Kuroe.Host.Platform.CatalogModel;
using Xunit;

namespace Kuroe.Host.Composition.Tests.CatalogModel;

/// <summary>目录工具视图：提供商与模型取自同一份快照，凭据只报是否已设置。</summary>
public sealed class ToolCatalogViewTests
{
    [Fact(DisplayName = "读取报告提供方模型与选择且不含凭据")]
    public void ReadReportsProvidersModelsAndSelectionWithoutCredentials()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();
        ToolCatalogView view = new(fixture.Catalog, fixture.Models);

        CatalogSummary summary = view.Read();

        ProviderInfo provider = Assert.Single(summary.Providers);
        Assert.Equal("test", provider.Name);
        Assert.Equal("https://example.invalid/v1", provider.Endpoint);
        Assert.True(provider.CredentialSet);
        ModelInfo model = Assert.Single(summary.Models);
        Assert.Equal("fake", model.Name);
        Assert.Equal("test", model.Provider);
        Assert.Equal("fake", summary.CurrentModel);

        CatalogKuroeInfoTool tool = new(view);
        JsonElement data = tool.Function
            .Invoke(new ToolCallArguments(new Dictionary<string, object?>())).Value.Data;

        JsonElement dataProvider = Assert.Single(data.GetProperty("providers").EnumerateArray());
        Assert.Equal("test", dataProvider.GetProperty("name").GetString());
        Assert.True(dataProvider.GetProperty("credentialSet").GetBoolean());
        Assert.Equal("fake", Assert.Single(data.GetProperty("models").EnumerateArray())
            .GetProperty("name").GetString());
    }
}
