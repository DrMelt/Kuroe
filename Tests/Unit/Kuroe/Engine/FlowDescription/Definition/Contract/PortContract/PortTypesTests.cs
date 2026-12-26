using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Xunit;

namespace Kuroe.FlowDescription.Definition.Contract.Tests.PortContract;

/// <summary>内置端口类型：名字、语义、默认模式与允许的模式集合，模式支持不依赖外部注册表。</summary>
public sealed class PortTypesTests
{
    [Fact(DisplayName = "内置类型声明支持模式与默认值")]
    public void BuiltInTypesDeclareSupportedModesAndDefaults()
    {
        Assert.Multiple(
            () => Assert.Equal("Text", PortTypes.Text.Name),
            () => Assert.Equal(PortSemantics.Text, PortTypes.Text.Semantics),
            () => Assert.Equal(PortMode.Plain, PortTypes.Text.DefaultMode),
            () => Assert.True(PortTypes.Text.Supports(PortMode.Plain)),
            () => Assert.True(PortTypes.Text.Supports(PortMode.Trigger)),
            () => Assert.True(PortTypes.Text.Supports(PortMode.Constant)));

        Assert.Multiple(
            () => Assert.Equal("Context", PortTypes.Context.Name),
            () => Assert.Equal(PortSemantics.Context, PortTypes.Context.Semantics),
            () => Assert.Equal(PortMode.Plain, PortTypes.Context.DefaultMode),
            () => Assert.True(PortTypes.Context.Supports(PortMode.Plain)),
            () => Assert.False(PortTypes.Context.Supports(PortMode.Trigger)),
            () => Assert.True(PortTypes.Context.Supports(PortMode.Constant)));

        Assert.Multiple(
            () => Assert.Equal("Signal", PortTypes.Signal.Name),
            () => Assert.Equal(PortSemantics.Signal, PortTypes.Signal.Semantics),
            () => Assert.Equal(PortMode.Plain, PortTypes.Signal.DefaultMode),
            () => Assert.True(PortTypes.Signal.Supports(PortMode.Plain)),
            () => Assert.True(PortTypes.Signal.Supports(PortMode.Trigger)),
            () => Assert.True(PortTypes.Signal.Supports(PortMode.Constant)));
    }

    [Fact(DisplayName = "未初始化的类型不支持任何模式")]
    public void DefaultTypeSupportsNoMode()
    {
        PortType type = default;

        Assert.False(type.Supports(PortMode.Plain));
        Assert.False(type.Supports(PortMode.Trigger));
        Assert.False(type.Supports(PortMode.Constant));
    }

    [Fact(DisplayName = "声明端口类型拒绝未定义的语义与模式")]
    public void CreateRejectsUndefinedEnumValues()
    {
        Assert.Throws<ArgumentException>(() =>
            PortType.Create("Audit", (PortSemantics)99, PortMode.Plain, PortMode.Plain));
        Assert.Throws<ArgumentException>(() =>
            PortType.Create("Audit", PortSemantics.Text, (PortMode)99, PortMode.Plain));
        Assert.Throws<ArgumentException>(() =>
            PortType.Create("Audit", PortSemantics.Text, PortMode.Plain, (PortMode)99));
        Assert.False(PortTypes.Text.Supports((PortMode)99));
        Assert.False(PortTypes.Text.Supports((PortMode)(-1)));
    }
}