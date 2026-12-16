using ApiHub.Contract.Models;
using ErrorOr;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Host.Platform.CatalogModel;
using Kuroe.Host.Composition.Tests.Support;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Composition.Tests.CatalogModel;

/// <summary>模型选择与注销的联动：选择要求已注册，注销当前模型即取消选择。</summary>
public sealed class ModelServiceTests
{
    [Fact(DisplayName = "选择未注册模型被拒绝")]
    public void SelectingAnUnregisteredModelIsRejected()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();

        ErrorOr<ModelSelection> selected = fixture.Models.Select(ModelName.Create("nope").Value);

        selected.AssertErrorCode(CatalogErrorCodes.ModelNotFound);
        Assert.Equal("fake", fixture.Models.Current?.Value);
    }

    [Fact(DisplayName = "没有选择时取消不改变状态")]
    public void UnselectWithoutASelectionChangesNothing()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();
        Assert.False(fixture.Models.Unselect().IsError);

        ErrorOr<ModelSelection> again = fixture.Models.Unselect();

        Assert.False(again.IsError);
        Assert.False(again.Value.Changed);
    }

    [Fact(DisplayName = "删除当前模型取消选择")]
    public void RemovingTheCurrentModelCancelsTheSelection()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();

        ErrorOr<ModelRemoval> removal = fixture.Models.Remove(ModelName.Create("fake").Value);

        Assert.False(removal.IsError);
        Assert.Null(fixture.Models.Current);
        Assert.Empty(removal.Value.Failures);
        Assert.DoesNotContain(fixture.Catalog.Snapshot().Models,
            model => model.ModelName.Value == "fake");
    }

    [Fact(DisplayName = "删除未选模型保留选择")]
    public void RemovingAnUnselectedModelKeepsTheSelection()
    {
        ModelServiceFixture fixture = ModelServiceFixture.Create();
        Assert.False(fixture.Catalog.AddModel(
            ModelName.Create("m2").Value,
            ProviderName.Create("test").Value,
            ProviderModelName.Create("m2").Value).IsError);
        Assert.False(fixture.Models.Select(ModelName.Create("m2").Value).IsError);

        ErrorOr<ModelRemoval> removal = fixture.Models.Remove(ModelName.Create("fake").Value);

        Assert.False(removal.IsError);
        Assert.Equal("m2", fixture.Models.Current?.Value);
        Assert.Empty(removal.Value.Failures);
    }
}
