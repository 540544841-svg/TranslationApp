using TranslationApp.Core.Translation;
using Xunit;

namespace TranslationApp.Tests;

public sealed class HttpClientProviderTests
{
    [Fact]
    public void Get_同一代理配置复用客户端_仅修改密码时重建()
    {
        var options = new ProxyOptions("127.0.0.1", 7890, "user", "old-password");
        var provider = new HttpClientProvider
        {
            ProxyResolver = _ => options,
        };

        var first = provider.Get(ProxyScope.All);
        var same = provider.Get(ProxyScope.All);
        Assert.Same(first, same);

        options = options with { Password = "new-password" };
        var changed = provider.Get(ProxyScope.All);

        Assert.NotSame(first, changed);
        provider.Dispose();
    }

    [Fact]
    public void CacheKey_不包含明文密码()
    {
        const string password = "super-secret-proxy-password";
        var options = new ProxyOptions("127.0.0.1", 7890, "user", password);

        Assert.DoesNotContain(password, options.CacheKey, StringComparison.Ordinal);
        Assert.NotEqual(
            new ProxyOptions("127.0.0.1", 7890, "user", "other").CacheKey,
            options.CacheKey);
    }

    /// <summary>Bing 直连通道（2026-11-09）：不询问代理配置、永久复用，且与走代理的客户端彼此独立。</summary>
    [Fact]
    public void GetDirect_永不询问代理配置_且永久复用()
    {
        var calls = 0;
        var provider = new HttpClientProvider
        {
            ProxyResolver = _ =>
            {
                calls++;
                return new ProxyOptions("127.0.0.1", 7890, null, null);
            },
        };

        var direct = provider.GetDirect();
        var again = provider.GetDirect();

        Assert.Same(direct, again);
        Assert.Equal(0, calls); // 完全不看「代理作用范围」
        Assert.NotSame(provider.Get(ProxyScope.All), direct);
        provider.Dispose();
    }

    /// <summary>关键口径：HttpClientHandler 默认 UseProxy=true，Proxy=null 时仍走系统代理；直连必须显式关掉。</summary>
    [Fact]
    public void CreateHandler_直连关闭系统代理_其它引擎维持原行为()
    {
        using var direct = TranslationHttpClientFactory.CreateHandler(null, bypassSystemProxy: true);
        Assert.False(direct.UseProxy);

        using var plain = TranslationHttpClientFactory.CreateHandler(null, bypassSystemProxy: false);
        Assert.True(plain.UseProxy); // 既有行为：不指定代理时仍可用系统代理

        using var explicitProxy = TranslationHttpClientFactory.CreateHandler(
            new System.Net.WebProxy("http://127.0.0.1:7890"), bypassSystemProxy: false);
        Assert.True(explicitProxy.UseProxy);
        Assert.NotNull(explicitProxy.Proxy);
    }
}
