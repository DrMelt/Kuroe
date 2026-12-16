using System.Net;
using System.Text.Json.Nodes;
using Kuroe.Host.Composition.Configuration.Model;
using Kuroe.Host.Platform;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Configuration;

/// <summary>网络代理模式与地址校验。</summary>
public sealed class NetworkSettingsTests
{
    [Fact(DisplayName = "没有代理时保持进程默认")]
    public void AbsentProxyKeepsTheProcessDefault()
    {
        NetworkSettings settings = NetworkSettings.From(null).ThrowIfError();

        Assert.Null(settings.Proxy);
        Assert.Null(settings.CreateProxy());
    }

    [Theory(DisplayName = "系统代理模式保持进程默认代理")]
    [InlineData("system", Label = "系统模式")]
    [InlineData("SYSTEM", Label = "大写系统模式")]
    public void SystemModeKeepsTheProcessDefault(string value)
    {
        NetworkSettings settings = NetworkSettings.From(Section(value)).ThrowIfError();

        Assert.Null(settings.CreateProxy());
    }

    [Fact(DisplayName = "直连模式绕过每个目标")]
    public void DirectModeBypassesEveryDestination()
    {
        WebProxy proxy = Assert.IsType<WebProxy>(
            NetworkSettings.From(Section("direct")).ThrowIfError().CreateProxy());

        Assert.Null(proxy.Address);
        Assert.True(proxy.IsBypassed(new Uri("https://api.example.com/v1")));
    }

    [Theory(DisplayName = "受支持的代理地址被接受并给出代理")]
    [InlineData("http://127.0.0.1:7890", Label = "HTTP 代理")]
    [InlineData("https://proxy.example.com:8443", Label = "HTTPS 代理")]
    [InlineData("socks4://127.0.0.1:1080", Label = "SOCKS4 代理")]
    [InlineData("socks5://127.0.0.1:1080", Label = "SOCKS5 代理")]
    public void SupportedProxyAddressesAreAccepted(string value)
    {
        NetworkSettings settings = NetworkSettings.From(Section(value)).ThrowIfError();

        Assert.NotNull(settings.CreateProxy());
    }

    [Theory(DisplayName = "不受支持的代理值被拒绝")]
    [InlineData("ftp://127.0.0.1:21", Label = "FTP 协议")]
    [InlineData("127.0.0.1:7890", Label = "缺少协议")]
    [InlineData("http://", Label = "缺少主机")]
    [InlineData("none", Label = "无代理")]
    public void InvalidProxyValuesAreRejected(string value)
    {
        NetworkSettings.From(Section(value)).AssertErrorCode(SettingsErrorCodes.Proxy);
    }

    [Fact(DisplayName = "应用把配置的代理交给给定的写入动作")]
    public void ApplyHandsTheConfiguredProxyToTheWriter()
    {
        IWebProxy? assigned = null;

        NetworkSettings.From(Section("http://127.0.0.1:7890"))
            .ThrowIfError()
            .Apply(proxy => assigned = proxy);

        WebProxy applied = Assert.IsType<WebProxy>(assigned);

        Assert.Equal(new Uri("http://127.0.0.1:7890"), applied.Address);
    }

    [Fact(DisplayName = "系统模式下应用不写入代理")]
    public void ApplyWritesNothingInSystemMode()
    {
        bool written = false;

        NetworkSettings.From(Section("system")).ThrowIfError().Apply(_ => written = true);

        Assert.False(written);
    }

    private static JsonObject Section(string proxy) =>
        new() { [nameof(NetworkSettings.Proxy)] = proxy };
}
