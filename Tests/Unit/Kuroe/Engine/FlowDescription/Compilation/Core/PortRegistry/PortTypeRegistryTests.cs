using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Xunit;

namespace Kuroe.FlowDescription.Compilation.Tests.PortRegistry;

/// <summary>端口类型注册表：按名字解析内置与自定义类型，名字不区分大小写，同名重复与非法声明被拒绝。</summary>
public sealed class PortTypeRegistryTests
{
    [Fact(DisplayName = "解析不区分大小写且类型不带模式后缀")]
    public void ParseIsCaseInsensitiveAndTypesHaveNoModeSuffixes()
    {
        PortTypeRegistry registry = new();

        Assert.True(registry.TryParse("text", out PortType parsed));
        Assert.Equal(PortTypes.Text, parsed);
        Assert.False(registry.TryParse("TextTrigger", out _));
        Assert.False(registry.TryParse("TextConstant", out _));
        Assert.False(registry.TryParse("Unknown", out _));
        Assert.False(registry.TryParse(null, out _));
    }

    [Fact(DisplayName = "注册声明模式并拒绝非法注册")]
    public void RegisterDeclaresModesAndRejectsInvalidRegistration()
    {
        PortTypeRegistry registry = new();
        PortType audit = registry.Register("Audit", PortSemantics.Text, PortMode.Plain,
            PortMode.Plain, PortMode.Constant);

        Assert.Equal("Audit", audit.Name);
        Assert.Equal(PortSemantics.Text, audit.Semantics);
        Assert.Equal(PortMode.Plain, audit.DefaultMode);
        Assert.True(audit.Supports(PortMode.Plain));
        Assert.False(audit.Supports(PortMode.Trigger));
        Assert.True(audit.Supports(PortMode.Constant));
        Assert.True(registry.TryParse("audit", out PortType parsed));
        Assert.Equal(audit, parsed);
        Assert.False(new PortTypeRegistry().TryParse("Audit", out _));

        Assert.Throws<InvalidOperationException>(() =>
            registry.Register("Audit", PortSemantics.Text, PortMode.Plain, PortMode.Plain));
        Assert.Throws<InvalidOperationException>(() =>
            registry.Register("text", PortSemantics.Text, PortMode.Plain, PortMode.Plain));
        Assert.Throws<ArgumentException>(() =>
            registry.Register("EmptyModes", PortSemantics.Text, PortMode.Plain));
        Assert.Throws<ArgumentException>(() =>
            registry.Register("BadDefault", PortSemantics.Text, PortMode.Trigger, PortMode.Plain));
        Assert.Throws<ArgumentException>(() =>
            registry.Register(" ", PortSemantics.Text, PortMode.Plain, PortMode.Plain));
        Assert.Throws<ArgumentException>(() =>
            registry.Register("BadSemantics", (PortSemantics)99, PortMode.Plain, PortMode.Plain));
        Assert.Throws<ArgumentException>(() =>
            registry.Register("BadMode", PortSemantics.Text, PortMode.Plain, (PortMode)99));
    }
}
