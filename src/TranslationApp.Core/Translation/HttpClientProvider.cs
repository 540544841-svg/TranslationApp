using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;

namespace TranslationApp.Core.Translation;

/// <summary>代理作用范围（FR-018）。</summary>
public enum ProxyScope
{
    /// <summary>
    /// 仅国外引擎走代理：Google / Azure / DeepL / AI（13.1.1），
    /// Bing/腾讯/百度等国内可达引擎直连，避免绕路。
    /// 枚举值名保持不变（配置文件里存的是 googleOnly，改了会导致旧配置失效）。
    /// </summary>
    GoogleOnly,

    /// <summary>全部引擎走代理。</summary>
    All,
}

/// <summary>代理配置（原始值，含明文密码；仅在内存中传递，不落盘）。</summary>
public sealed record ProxyOptions(string Host, int Port, string? UserName, string? Password, string Scheme = "http")
{
    public bool IsValid => !string.IsNullOrWhiteSpace(Host) && Port is > 0 and <= 65535;

    /// <summary>规范化协议名（仅支持 http / socks5，见 FR-018）。</summary>
    public string NormalizedScheme =>
        string.Equals(Scheme, "socks5", StringComparison.OrdinalIgnoreCase) ? "socks5" : "http";

    /// <summary>
    /// 构造代理。协议名必须显式带上：.NET 6+ 的 WebProxy 支持 <c>socks5://</c>，
    /// 但默认（无协议）会被当作 HTTP 代理，因此 SOCKS5 必须拼出 scheme。
    /// </summary>
    public IWebProxy CreateWebProxy()
    {
        var proxy = new WebProxy($"{NormalizedScheme}://{Host}:{Port}");
        if (!string.IsNullOrEmpty(UserName))
        {
            proxy.Credentials = new NetworkCredential(UserName, Password ?? "");
        }

        return proxy;
    }

    /// <summary>用于缓存键：协议、端点、用户名与密码摘要任一变化都必须重建客户端。</summary>
    public string CacheKey
    {
        get
        {
            var credentialHash = Convert.ToHexString(SHA256.HashData(
                Encoding.UTF8.GetBytes($"{UserName ?? ""}\u0000{Password ?? ""}")));
            return $"{NormalizedScheme}://{Host}:{Port}:{credentialHash}";
        }
    }
}

/// <summary>
/// 按代理配置提供 HttpClient 的单一入口（FR-018）。
/// 引擎向它取客户端，因此代理设置的变更对两个引擎同时生效，无需重建引擎实例。
/// 客户端按配置缓存：相同配置复用（保持 Cookie 会话与连接池），配置变更时重建。
/// </summary>
public sealed class HttpClientProvider : IDisposable
{
    private readonly object _gate = new();
    private readonly Dictionary<ProxyScope, (string Key, HttpClient Client)> _cache = new();
    private HttpClient? _directClient;

    /// <summary>由宿主注入当前代理配置（返回 null 表示不使用代理）。</summary>
    public Func<ProxyScope, ProxyOptions?>? ProxyResolver { get; set; }

    /// <summary>
    /// 仅供单元测试：注入固定客户端，用于在不联网的前提下验证引擎的请求构造与重试/轮换策略。
    /// 生产路径不会设置该属性。
    /// </summary>
    internal Func<ProxyScope, HttpClient?>? ClientOverrideForTests { get; set; }

    /// <summary>取得指定作用范围下应使用的 HttpClient。</summary>
    public HttpClient Get(ProxyScope scope)
    {
        if (ClientOverrideForTests?.Invoke(scope) is { } overridden)
        {
            return overridden;
        }

        var proxy = ProxyResolver?.Invoke(scope);
        var usable = proxy is { IsValid: true } ? proxy : null;
        var key = usable is null ? "direct" : usable.CacheKey;

        lock (_gate)
        {
            if (_cache.TryGetValue(scope, out var cached))
            {
                if (cached.Key == key)
                {
                    return cached.Client;
                }

                cached.Client.Dispose(); // 代理配置已变更，重建客户端
            }

            var client = TranslationHttpClientFactory.Create(
                usable?.CreateWebProxy());
            _cache[scope] = (key, client);
            return client;
        }
    }

    /// <summary>
    /// 取得**永不走代理**的客户端（系统代理也绕过，且不询问 <see cref="ProxyResolver"/>）。
    /// Bing 专用（2026-11-09）：代理软件会破坏 cn.bing.com 的令牌页与 ttranslatev3 会话
    /// （401 / 空响应），所以 Bing 的出口必须锁死直连。该客户端与代理配置无关，永久复用。
    /// </summary>
    public HttpClient GetDirect()
    {
        lock (_gate)
        {
            return _directClient ??= TranslationHttpClientFactory.CreateDirect();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            // 注意：字典值的类型是 (string Key, HttpClient Client) 元组，
            // 需要对 KeyValuePair 与元组做两次解构才能取到 HttpClient 本身
            foreach (var (_, (_, client)) in _cache)
            {
                client.Dispose();
            }

            _cache.Clear();

            _directClient?.Dispose();
            _directClient = null;
        }
    }
}
