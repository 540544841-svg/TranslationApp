using System.Net;
using System.Net.Http;

namespace TranslationApp.Core.Translation;

/// <summary>
/// 翻译引擎共用的 HttpClient 工厂。
/// 必须使用真实浏览器 UA：Bing 接口对爬虫特征 UA 直接返回 401（实测极简 UA 失败、完整 Chrome UA 成功）；
/// 同时启用 Cookie 容器，因为 Bing 的页面令牌与后续请求需在同一会话内。
/// </summary>
public static class TranslationHttpClientFactory
{
    public const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    /// <summary>
    /// 创建引擎专用 HttpClient。超时设为兜底上限（60s），实际每请求预算由各引擎按文本长度用
    /// CancellationToken 精确控制：短文本 8s（FR-006），长文本按比例放宽（服务端翻译耗时更长）。
    /// </summary>
    /// <param name="proxy">代理（FR-018）；null 表示直连。</param>
    /// <param name="timeout">兜底超时，默认 60s。</param>
    public static HttpClient Create(IWebProxy? proxy = null, TimeSpan? timeout = null) =>
        Build(proxy, timeout, bypassSystemProxy: false);

    /// <summary>
    /// 创建**永不走代理**的客户端（系统代理也绕过）。Bing 专用（2026-11-09）：
    /// 用户的系统代理/代理软件会破坏 cn.bing.com 的令牌页与 ttranslatev3 会话（401 / 空响应），
    /// 因此 Bing 必须锁死直连，不受「代理作用范围」与系统代理设置影响。
    /// </summary>
    public static HttpClient CreateDirect(TimeSpan? timeout = null) =>
        Build(proxy: null, timeout, bypassSystemProxy: true);

    /// <summary>测试可见：按参数生成 handler，用于验证 UseProxy 口径（直连必须显式关掉系统代理）。</summary>
    internal static HttpClientHandler CreateHandler(IWebProxy? proxy, bool bypassSystemProxy)
    {
        var handler = new HttpClientHandler
        {
            UseCookies = true,
            CookieContainer = new CookieContainer(),
        };

        if (proxy is not null)
        {
            handler.Proxy = proxy;
            handler.UseProxy = true;
        }
        else if (bypassSystemProxy)
        {
            // HttpClientHandler 默认 UseProxy=true：Proxy 为 null 时仍会走系统代理（WinINet）。
            // 「直连」必须显式关掉，否则代理软件一开就接管 Bing。
            handler.UseProxy = false;
        }

        return handler;
    }

    private static HttpClient Build(IWebProxy? proxy, TimeSpan? timeout, bool bypassSystemProxy)
    {
        var client = new HttpClient(CreateHandler(proxy, bypassSystemProxy))
        {
            Timeout = timeout ?? TimeSpan.FromSeconds(60),
        };

        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9,en;q=0.8");
        return client;
    }
}
