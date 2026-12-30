using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace MultimodalTool.Core;

public static class ApiClient
{
    /// <summary>
    /// 连接选路：auto（默认，自动探测）/ direct（强制直连）/ proxy（优先代理）。
    /// 不再按“是否内网 IP”硬编码直连——EasyConnect 这类代理型 VPN 恰恰要求走本地代理，
    /// 而 WireGuard / 虚拟网卡型 VPN 要求直连，只能实测决定。
    /// </summary>
    public static string RouteMode { get; set; } = "auto";

    private static readonly HttpClient DirectHttp = CreateHttp(useProxy: false);
    private static readonly HttpClient SystemHttp = CreateHttp(useProxy: true);

    private static HttpClient CreateHttp(bool useProxy) => new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        ConnectTimeout = TimeSpan.FromSeconds(20),
        MaxConnectionsPerServer = 2048,
        UseProxy = useProxy,
    })
    { Timeout = Timeout.InfiniteTimeSpan };

    private sealed record RouteTarget(HttpClient Client, string Label);
    private sealed record CachedRoutes(IReadOnlyList<RouteTarget> Routes, DateTime At);

    private static readonly ConcurrentDictionary<string, CachedRoutes> RouteCache = new();
    private static readonly ConcurrentDictionary<string, HttpClient> ProxyClients = new();
    private static readonly TimeSpan RouteTtl = TimeSpan.FromMinutes(3);

    /// <summary>VPN 刚连上、切换网络后调用，强制重新选路。</summary>
    public static void InvalidateRoutes() => RouteCache.Clear();

    public static bool IsIntranetHost(string host)
    {
        var h = (host ?? "").Trim().Trim('[', ']').ToLowerInvariant();
        if (h is "localhost" || h.EndsWith(".local", StringComparison.Ordinal)
            || h.EndsWith(".internal", StringComparison.Ordinal) || h.EndsWith(".lan", StringComparison.Ordinal))
            return true;
        if (IPAddress.TryParse(h, out var ip))
        {
            if (IPAddress.IsLoopback(ip)) return true;
            var bytes = ip.GetAddressBytes();
            if (bytes.Length == 4)
            {
                return bytes[0] == 10
                       || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
                       || (bytes[0] == 192 && bytes[1] == 168)
                       || (bytes[0] == 169 && bytes[1] == 254)
                       || bytes[0] == 0;
            }
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal
                   || (bytes.Length == 16 && (bytes[0] & 0xFE) == 0xFC); // fc00::/7
        }
        // 不带点的主机名通常由内网 DNS / hosts 解析
        return !h.Contains('.');
    }

    // ------------------------------------------------------------------ 自动选路
    // 直连 / 系统代理 / 本地 HTTP·SOCKS5 代理，按实测结果排序并缓存。
    // 判定依据是「能否真的连上目标」而不是「目标看起来像不像内网 IP」。

    private static async Task<IReadOnlyList<RouteTarget>> GetRoutesAsync(Uri uri, CancellationToken ct)
    {
        var key = $"{uri.Host}:{uri.Port}";
        if (RouteCache.TryGetValue(key, out var hit) && DateTime.UtcNow - hit.At < RouteTtl)
            return hit.Routes;

        var routes = new List<RouteTarget>();
        var direct = new RouteTarget(DirectHttp, Loc.T("直连", "Direct"));
        var mode = (RouteMode ?? "auto").Trim().ToLowerInvariant();
        var sys = ReadSystemProxy();
        // 系统代理在每次选路时重新构造：EasyConnect 等客户端可能在程序启动后才写注册表
        var sysClient = sys.Enabled ? BuildSystemProxyClient(sys.Server) : null;
        var sysRoute = sysClient is null
            ? null
            : new RouteTarget(sysClient, Loc.F("系统代理({0})", "System proxy ({0})", sys.Server));

        if (mode == "direct")
        {
            routes.Add(direct);
        }
        else if (mode == "proxy")
        {
            if (sysRoute is not null) routes.Add(sysRoute);
            routes.AddRange(await DiscoverLocalProxiesAsync(uri, ct));
            routes.Add(direct);
        }
        else
        {
            // 先实测直连：虚拟网卡型 VPN（WireGuard / EasyConnect 虚拟网卡）能直连；
            // 代理型 VPN（EasyConnect 代理模式）直连必然失败，改走系统/本地代理。
            var directOk = await TcpConnectAsync(uri.Host, uri.Port, 1200, ct);
            if (directOk)
            {
                routes.Add(direct);
                if (sysRoute is not null) routes.Add(sysRoute);
            }
            else
            {
                if (sysRoute is not null) routes.Add(sysRoute);
                routes.AddRange(await DiscoverLocalProxiesAsync(uri, ct));
                routes.Add(direct);
            }
        }

        var distinct = routes.GroupBy(r => r.Label).Select(g => g.First()).ToList();
        if (distinct.Count == 0) distinct.Add(direct);
        // 缓存只增不减会随连接过的目标累积：超过上限就整体清空，下次访问重新实测。
        if (RouteCache.Count >= 64) RouteCache.Clear();
        RouteCache[key] = new CachedRoutes(distinct, DateTime.UtcNow);
        return distinct;
    }

    private static async Task<List<RouteTarget>> DiscoverLocalProxiesAsync(Uri target, CancellationToken ct)
    {
        var ports = new SortedSet<int> { 7890, 7897, 7891, 1080, 10808, 10809, 1087, 8888, 8080, 3128, 8118, 2080 };
        foreach (var name in new[] { "ALL_PROXY", "all_proxy", "HTTPS_PROXY", "https_proxy", "HTTP_PROXY", "http_proxy" })
            if (TryParseProxyPort(Environment.GetEnvironmentVariable(name), out var port)) ports.Add(port);

        // 端口扫描设总时限，避免某个半开端口拖慢失败提示
        using var scanCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        scanCts.CancelAfter(2500);
        var probes = ports.Select(async port =>
        {
            if (await HttpProxyReachesAsync(port, target, scanCts.Token)) return (Port: port, Kind: "HTTP");
            if (await SocksProxyReachesAsync(port, target, scanCts.Token)) return (Port: port, Kind: "SOCKS5");
            return (Port: port, Kind: "");
        }).ToList();

        var found = new List<RouteTarget>();
        foreach (var probe in await Task.WhenAll(probes))
        {
            if (probe.Kind == "HTTP")
                found.Add(new RouteTarget(GetHttpProxyClient(probe.Port),
                    Loc.F("本地 HTTP 代理 127.0.0.1:{0}", "Local HTTP proxy 127.0.0.1:{0}", probe.Port)));
            else if (probe.Kind == "SOCKS5")
                found.Add(new RouteTarget(GetSocksClient(probe.Port),
                    Loc.F("本地 SOCKS5 代理 127.0.0.1:{0}", "Local SOCKS5 proxy 127.0.0.1:{0}", probe.Port)));
        }
        return found;
    }

    private static bool TryParseProxyPort(string? value, out int port)
    {
        port = 0;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var text = value.Trim();
        var schemeAt = text.IndexOf("://", StringComparison.Ordinal);
        if (schemeAt >= 0) text = text[(schemeAt + 3)..];
        text = text.Split('/', ';')[0];
        var colon = text.LastIndexOf(':');
        return colon >= 0 && int.TryParse(text[(colon + 1)..], out port) && port is > 0 and < 65536;
    }

    private static async Task<bool> TcpConnectAsync(string host, int port, int timeoutMs, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeoutMs);
            using var client = new TcpClient();
            await client.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> HttpProxyReachesAsync(int port, Uri target, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(2000);
            using var client = new TcpClient();
            await client.ConnectAsync("127.0.0.1", port, cts.Token).ConfigureAwait(false);
            var stream = client.GetStream();
            var authority = $"{target.Host}:{target.Port}";
            var request = Encoding.ASCII.GetBytes(
                $"CONNECT {authority} HTTP/1.1\r\nHost: {authority}\r\nProxy-Connection: keep-alive\r\n\r\n");
            await stream.WriteAsync(request, cts.Token).ConfigureAwait(false);
            var status = await ReadAsciiLineAsync(stream, cts.Token).ConfigureAwait(false);
            return status is not null
                   && status.StartsWith("HTTP/", StringComparison.OrdinalIgnoreCase)
                   && status.Contains(" 200", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> SocksProxyReachesAsync(int port, Uri target, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(2000);
            using var client = new TcpClient();
            await client.ConnectAsync("127.0.0.1", port, cts.Token).ConfigureAwait(false);
            var stream = client.GetStream();
            await stream.WriteAsync(new byte[] { 5, 1, 0 }, cts.Token).ConfigureAwait(false);
            var greet = new byte[2];
            await ReadExactAsync(stream, greet, cts.Token).ConfigureAwait(false);
            if (greet[0] != 5 || greet[1] != 0) return false;
            await stream.WriteAsync(BuildSocksConnect(target.Host, target.Port), cts.Token).ConfigureAwait(false);
            var head = new byte[4];
            await ReadExactAsync(stream, head, cts.Token).ConfigureAwait(false);
            if (head[0] != 5 || head[1] != 0) return false;
            await SkipSocksAddressAsync(stream, head[3], cts.Token).ConfigureAwait(false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static async Task SkipSocksAddressAsync(NetworkStream stream, byte atyp, CancellationToken ct)
    {
        if (atyp == 3)
        {
            var len = new byte[1];
            await ReadExactAsync(stream, len, ct).ConfigureAwait(false);
            await ReadExactAsync(stream, new byte[len[0] + 2], ct).ConfigureAwait(false);
            return;
        }
        var skip = atyp switch { 1 => 6, 4 => 18, _ => 0 };
        if (skip > 0) await ReadExactAsync(stream, new byte[skip], ct).ConfigureAwait(false);
    }

    private static byte[] BuildSocksConnect(string host, int port)
    {
        var bytes = new List<byte> { 5, 1, 0 };
        if (IPAddress.TryParse(host, out var ip))
        {
            var raw = ip.GetAddressBytes();
            bytes.Add((byte)(raw.Length == 4 ? 1 : 4));
            bytes.AddRange(raw);
        }
        else
        {
            var name = Encoding.ASCII.GetBytes(host);
            bytes.Add(3);
            bytes.Add((byte)name.Length);
            bytes.AddRange(name);
        }
        bytes.Add((byte)(port >> 8));
        bytes.Add((byte)(port & 0xFF));
        return bytes.ToArray();
    }

    private static async Task ReadExactAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset), ct).ConfigureAwait(false);
            if (read == 0) throw new IOException(Loc.T("代理连接被关闭", "Proxy connection closed"));
            offset += read;
        }
    }

    private static async Task<string?> ReadAsciiLineAsync(Stream stream, CancellationToken ct)
    {
        var buffer = new List<byte>(128);
        var single = new byte[1];
        while (buffer.Count < 1024)
        {
            var read = await stream.ReadAsync(single.AsMemory(0, 1), ct).ConfigureAwait(false);
            if (read == 0) break;
            if (single[0] == (byte)'\n') break;
            if (single[0] != (byte)'\r') buffer.Add(single[0]);
        }
        return buffer.Count == 0 ? null : Encoding.ASCII.GetString(buffer.ToArray());
    }

    /// <summary>按当前注册表里的系统代理即时构造客户端（不缓存静态快照）。</summary>
    private static HttpClient? BuildSystemProxyClient(string server)
    {
        try
        {
            var text = (server ?? "").Trim();
            if (text.Length == 0 || text.StartsWith("PAC ", StringComparison.OrdinalIgnoreCase))
                return SystemHttp; // PAC / 空值交给 .NET 的默认代理
            if (text.Contains('='))
            {
                // 形如 http=127.0.0.1:8080;https=127.0.0.1:8443
                text = text.Split(';', StringSplitOptions.RemoveEmptyEntries)
                    .Select(pair => pair.Split('=', 2))
                    .Where(pair => pair.Length == 2 &&
                                   pair[0].Trim().Equals("http", StringComparison.OrdinalIgnoreCase))
                    .Select(pair => pair[1].Trim())
                    .FirstOrDefault() ?? "";
            }
            if (text.Length == 0) return SystemHttp;
            if (!text.Contains("://")) text = "http://" + text;
            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Port is <= 0 or > 65535)
                return SystemHttp;
            return ProxyClients.GetOrAdd("sys:" + uri.Authority, _ =>
                new HttpClient(new SocketsHttpHandler
                {
                    ConnectTimeout = TimeSpan.FromSeconds(20),
                    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                    MaxConnectionsPerServer = 2048,
                    UseProxy = true,
                    Proxy = new WebProxy($"http://{uri.Authority}"),
                })
                { Timeout = Timeout.InfiniteTimeSpan });
        }
        catch
        {
            return SystemHttp;
        }
    }

    private static HttpClient GetHttpProxyClient(int port) => ProxyClients.GetOrAdd("http:" + port, _ =>
        new HttpClient(new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(20),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            MaxConnectionsPerServer = 2048,
            UseProxy = true,
            Proxy = new WebProxy($"http://127.0.0.1:{port}"),
        })
        { Timeout = Timeout.InfiniteTimeSpan });

    private static HttpClient GetSocksClient(int port) => ProxyClients.GetOrAdd("socks:" + port, _ =>
    {
        var handler = new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(20),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            MaxConnectionsPerServer = 2048,
            UseProxy = false,
            ConnectCallback = async (context, ct) =>
            {
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync("127.0.0.1", port, ct).ConfigureAwait(false);
                    var stream = new NetworkStream(socket, ownsSocket: true);
                    await stream.WriteAsync(new byte[] { 5, 1, 0 }, ct).ConfigureAwait(false);
                    var greet = new byte[2];
                    await ReadExactAsync(stream, greet, ct).ConfigureAwait(false);
                    if (greet[0] != 5 || greet[1] != 0) throw new IOException(
                        Loc.T("SOCKS5 代理拒绝无认证连接", "SOCKS5 proxy rejected unauthenticated connection"));
                    await stream.WriteAsync(
                        BuildSocksConnect(context.DnsEndPoint.Host, context.DnsEndPoint.Port), ct).ConfigureAwait(false);
                    var head = new byte[4];
                    await ReadExactAsync(stream, head, ct).ConfigureAwait(false);
                    if (head[1] != 0) throw new IOException(
                        Loc.F("SOCKS5 代理连接目标失败（code={0}）",
                            "SOCKS5 proxy failed to connect to target (code={0})", head[1]));
                    await SkipSocksAddressAsync(stream, head[3], ct).ConfigureAwait(false);
                    return stream;
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
        };
        return new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
    });

    private static (bool Enabled, string Server) ReadSystemProxy()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
            var enabled = key?.GetValue("ProxyEnable") is int value && value != 0;
            var server = key?.GetValue("ProxyServer") as string ?? "";
            var pac = key?.GetValue("AutoConfigURL") as string ?? "";
            if (enabled) return (true, string.IsNullOrWhiteSpace(server) ? pac : server);
            if (!string.IsNullOrWhiteSpace(pac)) return (true, "PAC " + pac);
        }
        catch
        {
            // 读不到注册表时退回环境变量判断
        }
        foreach (var name in new[] { "HTTPS_PROXY", "https_proxy", "HTTP_PROXY", "http_proxy", "ALL_PROXY", "all_proxy" })
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(value)) return (true, value);
        }
        return (false, "");
    }

    /// <summary>
    /// 按候选路由依次发送；连接级失败自动换下一条（请求由工厂重新构造，避免复用已发送的报文）。
    /// </summary>
    public static async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> make, Uri uri,
        HttpCompletionOption option, CancellationToken ct)
    {
        var routes = await GetRoutesAsync(uri, ct);
        Exception? last = null;
        for (var i = 0; i < routes.Count; i++)
        {
            try
            {
                using var request = make();
                var response = await routes[i].Client.SendAsync(request, option, ct).ConfigureAwait(false);
                if ((int)response.StatusCode == 407 && i + 1 < routes.Count)
                {
                    response.Dispose();
                    last = new HttpRequestException(Loc.T("代理要求认证", "Proxy authentication required"));
                    continue;
                }
                if (i > 0)
                    RouteCache[$"{uri.Host}:{uri.Port}"] = new CachedRoutes(
                        routes.Skip(i).Concat(routes.Take(i)).ToList(), DateTime.UtcNow);
                return response;
            }
            catch (Exception ex) when (IsConnectFailure(ex, ct))
            {
                last = ex;
                if (i + 1 >= routes.Count) break;
                InvalidateRoutes();
            }
        }
        if (last is OperationCanceledException && !ct.IsCancellationRequested)
            throw new HttpRequestException(
                Loc.T("连接目标超时（20 秒内未建立连接）", "Connection to target timed out (not established within 20 seconds)"),
                last);
        throw last ?? new HttpRequestException(Loc.T("无法连接目标地址", "Unable to connect to target address"));
    }

    private static bool IsConnectFailure(Exception ex, CancellationToken ct) => ex switch
    {
        OperationCanceledException => !ct.IsCancellationRequested,
        HttpRequestException => true,
        IOException => true,
        SocketException => true,
        _ => false,
    };

    /// <summary>给掺水检测等模块复用同一套选路规则。</summary>
    public static Task<HttpResponseMessage> SendForTestAsync(Func<HttpRequestMessage> make, Uri uri,
        CancellationToken ct)
        => SendAsync(make, uri, HttpCompletionOption.ResponseContentRead, ct);

    /// <summary>连接失败后的诊断：实测直连/代理、查路由表与 VPN 网卡，给出可执行的结论。</summary>
    public static async Task<string> DiagnoseAsync(Uri uri, CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        sb.AppendLine(Loc.F("目标：{0}:{1}", "Target: {0}:{1}", uri.Host, uri.Port) +
                      (IsIntranetHost(uri.Host) ? Loc.T("（私网地址）", " (private address)") : ""));

        var routes = await GetRoutesAsync(uri, ct);
        sb.AppendLine(Loc.T("自动选路：", "Auto route: ") + string.Join(" → ", routes.Select(r => r.Label)));

        var directMs = await TimedTcpConnectAsync(uri.Host, uri.Port, 1500, ct);
        sb.AppendLine(directMs is null
            ? Loc.F("· 直连 TCP {0}:{1}：失败（1.5 秒内无响应）",
                "· Direct TCP {0}:{1}: failed (no response within 1.5 s)", uri.Host, uri.Port)
            : Loc.F("· 直连 TCP {0}:{1}：成功（{2:F0} ms）",
                "· Direct TCP {0}:{1}: succeeded ({2:F0} ms)", uri.Host, uri.Port, directMs.GetValueOrDefault()));

        var sys = ReadSystemProxy();
        sb.AppendLine(sys.Enabled
            ? Loc.F("· 系统代理：已开启 {0}", "· System proxy: enabled {0}", sys.Server)
            : Loc.T("· 系统代理：未开启", "· System proxy: disabled"));

        var proxies = await DiscoverLocalProxiesAsync(uri, ct);
        sb.AppendLine(proxies.Count == 0
            ? Loc.T("· 本地代理端口：未发现能到达该地址的 HTTP / SOCKS5 代理",
                "· Local proxy ports: no HTTP / SOCKS5 proxy found that can reach this address")
            : Loc.T("· 本地代理端口：", "· Local proxy ports: ") +
              string.Join(Loc.T("、", ", "), proxies.Select(p => p.Label)));

        IPAddress? target = null;
        if (IPAddress.TryParse(uri.Host, out var parsed))
        {
            target = parsed;
        }
        else
        {
            try
            {
                var resolved = await Dns.GetHostAddressesAsync(uri.Host, ct);
                target = resolved.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
            }
            catch
            {
                sb.AppendLine(Loc.T("· DNS 解析：失败", "· DNS resolution: failed"));
            }
        }

        var adapters = NetworkDiagnostics.GetAdapters();
        var vpnAdapters = adapters.Where(a => a.IsVpn).ToList();
        sb.AppendLine(vpnAdapters.Count == 0
            ? Loc.T("· VPN 网卡：未检测到", "· VPN adapters: none detected")
            : Loc.T("· VPN 网卡：", "· VPN adapters: ") + string.Join(Loc.T("；", "; "), vpnAdapters.Select(a =>
                Loc.F("{0}（{1}，{2}）", "{0} ({1}, {2})", a.Name, a.Status,
                    a.Subnets.Count == 0
                        ? Loc.T("无 IPv4 地址", "no IPv4 address")
                        : string.Join(Loc.T("、", ", "), a.Subnets)))));

        var viaVpn = false;
        if (target is not null)
        {
            var route = NetworkDiagnostics.FindBestRoute(target);
            if (route is null)
            {
                sb.AppendLine(Loc.T("· 路由匹配：系统里没有到该地址的路由",
                    "· Route match: no route to this address in the system"));
            }
            else
            {
                var adapter = NetworkDiagnostics.AdapterNameForInterface(route.Interface);
                viaVpn = adapter is not null && NetworkDiagnostics.IsVpnAdapter(adapter, adapter);
                sb.AppendLine(Loc.F("· 路由匹配：{0}", "· Route match: {0}", route) +
                              (adapter is null ? "" : Loc.F("；出口网卡 {0}", "; egress adapter {0}", adapter)));
            }
        }

        sb.AppendLine();
        if (directMs is not null)
        {
            sb.AppendLine(Loc.T("结论：目标端口可以直连。若请求仍失败，请检查 API Key、协议（OpenAI / Anthropic）与模型名。",
                "Conclusion: the target port is directly reachable. If requests still fail, check the API key, protocol (OpenAI / Anthropic), and model name."));
        }
        else if (viaVpn)
        {
            sb.AppendLine(Loc.T("结论：流量已经进入 VPN 隧道，但目标端口没有响应。",
                "Conclusion: traffic enters the VPN tunnel, but the target port does not respond."));
            sb.AppendLine(Loc.T("处理：确认目标服务已启动并监听该端口；让 VPN 管理员放通该地址/端口（公司防火墙或安全组）。",
                "Action: confirm the target service is running and listening on that port; ask the VPN administrator to allow this address/port (corporate firewall or security group)."));
        }
        else
        {
            sb.AppendLine(Loc.T("结论：该地址走的是普通网络出口，没有进入 VPN 隧道——这不是本程序的代理设置问题。",
                "Conclusion: this address uses the regular network egress and does not enter the VPN tunnel — this is not an issue with this app's proxy settings."));
            sb.AppendLine(Loc.T("处理建议：", "Suggestions:"));
            sb.AppendLine(Loc.T(
                "1) 让 VPN 管理员把该地址所在网段加入隧道（WireGuard 改 AllowedIPs；EasyConnect 需在资源授权里放通该 IP 段）；",
                "1) Ask the VPN administrator to route this address's subnet into the tunnel (for WireGuard, update AllowedIPs; for EasyConnect, allow this IP range in resource authorization);"));
            sb.AppendLine(Loc.T(
                "2) 若浏览器能打开而本程序不能：EasyConnect 代理模式下请用客户端自带的“诊断修复工具”修复虚拟网卡，" +
                "或保持 EasyConnect 的本地代理端口开启——本程序会自动探测 7890 / 1080 / 8888 等端口；",
                "2) If a browser can open it but this app cannot: in EasyConnect proxy mode, repair the virtual adapter with the client's built-in \"Diagnostic Repair Tool\", or keep EasyConnect's local proxy port open — this app automatically probes ports such as 7890 / 1080 / 8888;"));
            sb.AppendLine(Loc.T("3) 或改用隧道内可直接访问的服务地址（例如 10.x 网段）。",
                "3) Or switch to a service address directly reachable inside the tunnel (for example, a 10.x subnet)."));
        }

        var activeVpn = vpnAdapters.Where(a => a.IsConnected).ToList();
        if (!viaVpn && activeVpn.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine(Loc.T("提示：已连接但未被使用的 VPN 网卡：", "Note: connected but unused VPN adapters: ") +
                          string.Join(Loc.T("、", ", "), activeVpn.Select(a => a.Name)) +
                          Loc.T("。若目标属于该 VPN，说明它没有下发对应网段的路由。",
                              ". If the target belongs to this VPN, it has not pushed a route for the corresponding subnet."));
        }
        return sb.ToString().TrimEnd();
    }

    private static async Task<double?> TimedTcpConnectAsync(string host, int port, int timeoutMs, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeoutMs);
            using var client = new TcpClient();
            await client.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);
            return sw.Elapsed.TotalMilliseconds;
        }
        catch
        {
            return null;
        }
    }

    public static string NormalizeBase(string url) => (url ?? "").Trim().TrimEnd('/');

    public static string Endpoint(string baseUrl, string path)
    {
        baseUrl = NormalizeBase(baseUrl);
        if (baseUrl.EndsWith("/v1", StringComparison.OrdinalIgnoreCase) && path.StartsWith("/v1/"))
            path = path[3..];
        return baseUrl + path;
    }

    public static int ApproxTokens(int chars) => Math.Max(1, (int)Math.Round(chars / 1.5));

    public static Dictionary<string, string> Headers(string proto, string apiKey)
    {
        var headers = new Dictionary<string, string>
        {
            ["Content-Type"] = "application/json",
            ["Accept"] = "text/event-stream",
        };
        if (proto == "anthropic")
        {
            headers["x-api-key"] = apiKey;
            headers["anthropic-version"] = "2023-06-01";
        }
        else
        {
            headers["Authorization"] = $"Bearer {apiKey}";
        }
        return headers;
    }

    /// <summary>读取失败响应的 Retry-After（秒）；支持数字秒数与 HTTP 日期两种写法。</summary>
    private static double? ReadRetryAfterSeconds(HttpResponseMessage response)
    {
        var ra = response.Headers.RetryAfter;
        if (ra is not null)
        {
            if (ra.Delta is TimeSpan delta) return Math.Max(0, delta.TotalSeconds);
            if (ra.Date is DateTimeOffset at) return Math.Max(0, (at - DateTimeOffset.UtcNow).TotalSeconds);
        }
        IEnumerable<string>? values = null;
        if (!response.Headers.TryGetValues("retry-after", out values) &&
            !response.Content.Headers.TryGetValues("retry-after", out values))
            return null;
        foreach (var raw in values)
        {
            var text = raw.Trim();
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
                return Math.Max(0, seconds);
            if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
                return Math.Max(0, (date - DateTimeOffset.UtcNow).TotalSeconds);
        }
        return null;
    }

    /// <summary>收集响应头里的限流配额字段（x-ratelimit-* / anthropic-ratelimit-* / x-rate-limit-*）。</summary>
    private static string ReadRateLimitHeaders(HttpResponseMessage response)
    {
        var pairs = new List<string>();
        void Collect(HttpHeaders headers)
        {
            foreach (var header in headers)
            {
                var name = header.Key.ToLowerInvariant();
                if (!name.StartsWith("x-ratelimit-", StringComparison.Ordinal) &&
                    !name.StartsWith("ratelimit-", StringComparison.Ordinal) &&
                    !name.StartsWith("anthropic-ratelimit-", StringComparison.Ordinal) &&
                    !name.StartsWith("x-rate-limit-", StringComparison.Ordinal))
                    continue;
                var value = string.Join(",", header.Value).Trim();
                if (value.Length > 80) value = value[..80];
                pairs.Add($"{name}={value}");
            }
        }
        Collect(response.Headers);
        Collect(response.Content.Headers);
        if (pairs.Count == 0) return "";
        var text = string.Join("; ", pairs.OrderBy(p => p, StringComparer.Ordinal));
        return text.Length > 300 ? text[..300] : text;
    }

    public static string ClassifyError(string? error)
    {
        var text = error ?? "";
        if (text.Contains("401") || text.Contains("403") || text.Contains("鉴权") ||
            text.Contains("invalid api key", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("unauthorized", StringComparison.OrdinalIgnoreCase))
            return "鉴权失败";
        if (text.Contains("402") || text.Contains("429") || text.Contains("quota", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("rate limit", StringComparison.OrdinalIgnoreCase) || text.Contains("额度"))
            return "限流或额度不足";
        if (text.Contains("404") || text.Contains("model_not_found", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("model not found", StringComparison.OrdinalIgnoreCase))
            return "模型不存在";
        if (text.Contains("timeout", StringComparison.OrdinalIgnoreCase) || text.Contains("timed out") ||
            text.Contains("超时"))
            return "网络超时";
        if (text.Contains("500") || text.Contains("502") || text.Contains("503") || text.Contains("504"))
            return "服务端错误";
        if (text.Contains("网络") || text.Contains("connect", StringComparison.OrdinalIgnoreCase))
            return "网络/协议错误";
        return "其他错误";
    }

    /// <summary>
    /// 带 HTTP 状态码的错误分类：优先用状态码区分 429 限流与 402 额度不足，
    /// 避免把“余额/额度耗尽”和“瞬时速率限制”混成同一类。
    /// </summary>
    public static string ClassifyError(string? error, int? statusCode)
    {
        switch (statusCode)
        {
            case 429: return "限流（429）";
            case 402: return "额度不足（402）";
            case 401 or 403: return "鉴权失败";
            case 404: return "模型不存在";
            case 408: return "网络超时";
            case >= 500: return "服务端错误";
        }
        var text = error ?? "";
        if (text.Contains("429") ||
            text.Contains("rate limit", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("too many requests", StringComparison.OrdinalIgnoreCase))
            return "限流（429）";
        if (text.Contains("402") || text.Contains("quota", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("insufficient balance", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("余额") || text.Contains("额度"))
            return "额度不足（402）";
        return ClassifyError(error);
    }

    /// <summary>错误分类内部键（ClassifyError 返回值保持中文稳定键）的本地化展示文案。</summary>
    public static string ErrorKindDisplay(string kind) => !Loc.IsEnglish ? kind : kind switch
    {
        "鉴权失败" => "Authentication Failed",
        "限流或额度不足" => "Rate Limited or Quota Exhausted",
        "限流（429）" => "Rate Limited (429)",
        "额度不足（402）" => "Quota / Balance Exhausted (402)",
        "模型不存在" => "Model Not Found",
        "网络超时" => "Network Timeout",
        "服务端错误" => "Server Error",
        "网络/协议错误" => "Network/Protocol Error",
        "其他错误" => "Other Error",
        _ => kind,
    };

    public static bool IsNonTextModel(string model)
    {
        var m = model.ToLowerInvariant();
        return new[]
        {
            "whisper", "tts", "embedding", "embed-", "rerank", "moderation",
            "dall-e", "image", "video", "veo", "sora", "kling", "seedance",
            "stable-diffusion", "flux", "wanx", "cogvideo", "audio", "speech",
        }.Any(m.Contains);
    }

    public static async Task<List<string>> FetchModelsAsync(string baseUrl, string apiKey, string proto,
        CancellationToken ct = default)
    {
        var url = Endpoint(baseUrl, "/v1/models");
        var uri = new Uri(url);
        using var response = await SendAsync(() =>
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            foreach (var (key, value) in Headers(proto == "anthropic" ? "openai" : proto, apiKey))
                if (key != "Content-Type" && key != "Accept")
                    request.Headers.TryAddWithoutValidation(key, value);
            return request;
        }, uri, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new ApiException((int)response.StatusCode, body);
        using var doc = JsonDocument.Parse(body);
        var models = new List<string>();
        if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in data.EnumerateArray())
            {
                if (item.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                    models.Add(id.GetString()!);
                else if (item.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String)
                    models.Add(name.GetString()!);
            }
        }
        else if (doc.RootElement.TryGetProperty("models", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in list.EnumerateArray())
            {
                if (item.TryGetProperty("id", out var id))
                    models.Add(id.GetString()!);
            }
        }
        return models.Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static async Task<LatencyResult> ProbeLatencyAsync(string baseUrl, string apiKey, string proto,
        int probes = 10, CancellationToken ct = default)
    {
        var result = new LatencyResult { Probes = probes };
        var url = Endpoint(baseUrl, "/v1/models");
        var uri = new Uri(url);
        // 选路探测不计入时延样本
        await GetRoutesAsync(uri, ct).ConfigureAwait(false);
        for (var i = 0; i < probes; i++)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                using var response = await SendAsync(() =>
                {
                    var request = new HttpRequestMessage(HttpMethod.Get, url);
                    foreach (var (key, value) in Headers(proto == "anthropic" ? "openai" : proto, apiKey))
                        if (key != "Content-Type" && key != "Accept")
                            request.Headers.TryAddWithoutValidation(key, value);
                    return request;
                }, uri, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                await response.Content.ReadAsByteArrayAsync(ct);
                sw.Stop();
                result.Samples.Add(sw.Elapsed.TotalMilliseconds);
            }
            catch
            {
                result.Samples.Add(double.NaN);
            }
            if (i < probes - 1)
                await Task.Delay(160, ct);
        }
        var valid = result.Samples.Where(x => !double.IsNaN(x)).ToList();
        result.Success = valid.Count > 0;
        if (result.Success)
        {
            result.Avg = valid.Average();
            result.Min = valid.Min();
            result.Max = valid.Max();
            var mean = result.Avg;
            result.Jitter = Math.Sqrt(valid.Sum(v => (v - mean) * (v - mean)) / valid.Count);
        }
        return result;
    }

    public static async Task<StreamResult> StreamOnceAsync(string baseUrl, string apiKey, string model,
        string proto = "openai", string? prompt = null, string system = "", int maxTokens = 1500,
        int timeout = 180, List<ChatMessage>? messages = null, CancellationToken ct = default,
        bool? reasoningOn = null, string? reasoningEffort = null,
        ModelCapability? capability = null, bool cacheControl = false,
        string? cachePrefix = null)
    {
        // 第一次带推理开关；若网关不认识这些字段（400/422），后续重试自动去掉，保证兼容性。
        var attempts = new List<(string Proto, bool StreamOptions, bool NewMaxTokens, bool Reasoning)>
        {
            (proto, true, false, reasoningOn is not null),
            (proto, true, false, false),
            (proto, false, false, false),
            (proto, false, true, false),
        };
        var alternate = proto == "anthropic" ? "openai" : "anthropic";
        attempts.Add((alternate, false, false, false));

        StreamResult? last = null;
        foreach (var attempt in attempts)
        {
            var payload = BuildPayload(attempt.Proto, model, prompt, system, maxTokens,
                attempt.StreamOptions, attempt.NewMaxTokens, messages,
                attempt.Reasoning ? reasoningOn : null,
                attempt.Reasoning ? reasoningEffort : null,
                attempt.Reasoning ? capability : null,
                cacheControl, cachePrefix);
            var result = await StreamAttemptAsync(baseUrl, apiKey, model, attempt.Proto, payload,
                maxTokens, timeout, ct);
            result.Model = model;
            if (result.Error is null)
                return result;
            last = result;
            if (result.StatusCode is not (400 or 404 or 405 or 415 or 422))
                break;
        }
        return last ?? new StreamResult { Model = model, Error = Loc.T("请求失败", "Request failed") };
    }

    private static async Task<StreamResult> StreamAttemptAsync(string baseUrl, string apiKey, string model,
        string proto, JsonObject body, int maxTokens, int timeout, CancellationToken ct)
    {
        var result = new StreamResult { Model = model, Proto = proto, MaxTokens = maxTokens };
        var path = proto == "openai" ? "/v1/chat/completions" : "/v1/messages";
        var url = Endpoint(baseUrl, path);
        var uri = new Uri(url);
        var json = body.ToJsonString();

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(timeout));
        var sw = Stopwatch.StartNew();
        HttpResponseMessage response;
        try
        {
            response = await SendAsync(() =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json"),
                };
                foreach (var (key, value) in Headers(proto, apiKey))
                    if (key != "Content-Type")
                        request.Headers.TryAddWithoutValidation(key, value);
                return request;
            }, uri, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result.Error = Loc.T("网络请求超时", "Network request timed out");
            return result;
        }
        catch (Exception ex)
        {
            result.Error = Loc.F("网络请求失败：{0}", "Network request failed: {0}", ex.Message);
            return result;
        }

        using (response)
        {
            result.StatusCode = (int)response.StatusCode;
            result.HeadersAt = sw.Elapsed.TotalMilliseconds;
            if (!response.IsSuccessStatusCode)
            {
                var detail = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                result.Error = $"HTTP {result.StatusCode}: {Truncate(detail, 500)}";
                result.RetryAfterSeconds = ReadRetryAfterSeconds(response);
                result.RateLimitHeaders = ReadRateLimitHeaders(response);
                return result;
            }

            var content = new StringBuilder();
            var reasoning = new StringBuilder();
            var itls = new List<double>();
            double? lastContentAt = null;
            var firstContentAt = (double?)null;
            var truncated = false;

            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                while (true)
                {
                    var line = await reader.ReadLineAsync(cts.Token).ConfigureAwait(false);
                    if (line is null) break;
                    if (result.FirstChunkAt is null && !string.IsNullOrWhiteSpace(line))
                        result.FirstChunkAt = sw.Elapsed.TotalMilliseconds;
                    if (!line.StartsWith("data:", StringComparison.Ordinal))
                        continue;
                    var data = line[5..].Trim();
                    if (data.Length == 0 || data == "[DONE]")
                        continue;
                    result.FirstSseAt ??= sw.Elapsed.TotalMilliseconds;
                    result.ChunkCount++;
                    JsonNode? node;
                    try { node = JsonNode.Parse(data); }
                    catch { continue; }
                    if (node is null) continue;

                    if (node["error"] is JsonNode errNode)
                    {
                        result.Error = errNode.ToJsonString();
                        return result;
                    }
                    if (node["usage"] is JsonNode usage)
                    {
                        // 只覆盖非空字段：Anthropic 的 message_delta 只带 output_tokens，
                        // 不能把 message_start 里已经读到的 input_tokens 清空。
                        if (ReadInt(usage["prompt_tokens"] ?? usage["input_tokens"]) is int pt)
                            result.PromptTokens = pt;
                        if (ReadInt(usage["completion_tokens"] ?? usage["output_tokens"]) is int compTok)
                            result.CompletionTokens = compTok;
                        if (ReadInt(usage["completion_tokens_details"]?["reasoning_tokens"]
                                    ?? usage["output_tokens_details"]?["reasoning_tokens"]) is int rt)
                            result.ReasoningTokens = rt;
                        if (ReadInt(usage["prompt_tokens_details"]?["cached_tokens"]
                                    ?? usage["cache_read_input_tokens"]
                                    ?? usage["prompt_cache_hit_tokens"]) is int cached)
                            result.CachedTokens = cached;
                    }

                    // Anthropic 流式的 usage 不在顶层：message_start 里是 message.usage.input_tokens，
                    // message_delta 里是 usage.output_tokens。不读这里会把输入 token 记成 0/1。
                    if (proto == "anthropic")
                    {
                        var eventType = node["type"]?.GetValue<string>();
                        if (eventType == "message_start" && node["message"]?["usage"] is JsonNode startUsage)
                        {
                            // Anthropic 的 input_tokens 只含未命中缓存的输入；总输入 = 未缓存 + 写入 + 读取。
                            // 缓存命中只算 cache_read_input_tokens，写入（cache_creation）不算命中。
                            var uncachedInput = ReadInt(startUsage["input_tokens"]);
                            var cacheCreation = ReadInt(startUsage["cache_creation_input_tokens"]);
                            var cacheRead = ReadInt(startUsage["cache_read_input_tokens"]);
                            if (uncachedInput is not null || cacheCreation is not null || cacheRead is not null)
                            {
                                result.PromptTokens = (uncachedInput ?? 0) + (cacheCreation ?? 0) + (cacheRead ?? 0);
                                result.CachedTokens = cacheRead ?? 0;
                            }
                        }
                        else if (eventType == "message_delta" && node["usage"] is JsonNode deltaUsage)
                        {
                            if (ReadInt(deltaUsage["output_tokens"]) is int dto)
                                result.CompletionTokens = dto;
                        }
                    }

                    var chunk = ExtractDelta(node, proto, out var isReasoning, out var finishReason);
                    if (!string.IsNullOrEmpty(finishReason))
                    {
                        result.FinishReason = finishReason;
                        truncated = finishReason is "length" or "max_tokens";
                    }
                    if (string.IsNullOrEmpty(chunk))
                        continue;

                    var now = sw.Elapsed.TotalMilliseconds;
                    if (firstContentAt is null)
                    {
                        firstContentAt = now;
                        result.Ttft = now;
                    }
                    else if (lastContentAt is not null)
                    {
                        var gap = now - lastContentAt.Value;
                        result.Ttst ??= gap;
                        itls.Add(gap);
                        if (result.ItlMax is null || gap > result.ItlMax.Value) result.ItlMax = gap;
                    }
                    if (!isReasoning && result.Ttfa is null)
                        result.Ttfa = now;
                    lastContentAt = now;
                    result.DeltaCount++;
                    if (isReasoning)
                        reasoning.Append(chunk);
                    else
                        content.Append(chunk);
                }
            }
            catch (OperationCanceledException)
            {
                if (content.Length == 0)
                {
                    result.Error = Loc.T("网络请求超时", "Network request timed out");
                    return result;
                }
            }
            catch (Exception ex)
            {
                if (content.Length == 0)
                {
                    result.Error = Loc.F("读取流式响应失败：{0}", "Failed to read streaming response: {0}", ex.Message);
                    return result;
                }
            }

            sw.Stop();
            result.Elapsed = sw.Elapsed.TotalMilliseconds;
            result.Output = content.ToString();
            result.ReasoningChars = reasoning.Length;
            result.ContentChars = content.Length;
            result.Chars = result.Output.Length;
            result.Preview = result.Output.Length > 240 ? result.Output[..240] : result.Output;

            if (string.IsNullOrWhiteSpace(result.Output) && reasoning.Length == 0)
            {
                result.Error = result.ReasoningTokens is > 0
                    ? Loc.F("仅返回思考内容（reasoning_tokens={0}，finish={1}），无正文",
                        "Only reasoning content returned (reasoning_tokens={0}, finish={1}), no answer text",
                        result.ReasoningTokens, result.FinishReason ?? "—")
                    : Loc.F("接口没有返回任何内容（HTTP 200，收到 {0} 个 SSE 事件，finish={1}）",
                        "API returned no content (HTTP 200, received {0} SSE events, finish={1})",
                        result.ChunkCount, result.FinishReason ?? "—");
                return result;
            }

            var exact = result.CompletionTokens is > 0;
            var tokens = exact
                ? result.CompletionTokens!.Value
                : Math.Max(1, ApproxTokens(Math.Max(result.Output.Length, reasoning.Length)));
            result.Tokens = tokens;
            result.Exact = exact;
            result.Truncated = truncated;
            var elapsed = Math.Max(result.Elapsed!.Value, 0.001);
            result.Tps = tokens / (elapsed / 1000.0);
            if (result.Ttft is > 0 && elapsed > result.Ttft)
            {
                result.TpsDecode = tokens / ((elapsed - result.Ttft.Value) / 1000.0);
                result.Tpot = (elapsed - result.Ttft.Value) / tokens;
            }
            result.ItlMedian = itls.Count > 0 ? Percentile(itls, 0.5) : null;
            result.ItlP90 = itls.Count > 0 ? Percentile(itls, 0.9) : null;
            result.ItlP99 = itls.Count >= 100 ? Percentile(itls, 0.99) : null;
            result.ItlMean = itls.Count > 0 ? itls.Average() : null;
            result.TpsE2e = result.Tps;
            if (result.Ttfa is > 0 && elapsed > result.Ttfa)
                result.TpsFullResponse = tokens / ((elapsed - result.Ttfa.Value) / 1000.0);
            result.Buffered = result.DeltaCount <= 2 && tokens > 20;
            result.StreamCredible = !result.Buffered && result.DeltaCount > 2;
            result.Elapsed = elapsed;
            result.TpsStream = result.TpsDecode;
            return result;
        }
    }

    public static async Task<StreamResult> StreamChatAsync(string baseUrl, string apiKey, string model,
        string proto, JsonArray messages, string system, int maxTokens, int timeout,
        CancellationToken ct = default, bool? reasoningOn = null, string? reasoningEffort = null,
        ModelCapability? capability = null)
    {
        var body = new JsonObject { ["model"] = model, ["stream"] = true };
        if (proto == "openai")
        {
            body["messages"] = messages.DeepClone();
            body["max_tokens"] = maxTokens;
            body["stream_options"] = new JsonObject { ["include_usage"] = true };
        }
        else
        {
            body["messages"] = messages.DeepClone();
            body["max_tokens"] = maxTokens;
            if (!string.IsNullOrWhiteSpace(system)) body["system"] = system;
        }
        ReasoningControl.Apply(body, proto, model, reasoningOn, reasoningEffort, capability);
        var result = await StreamAttemptAsync(baseUrl, apiKey, model, proto, body, maxTokens, timeout, ct);
        // 网关不认识推理开关字段时，去掉后重试一次
        if (reasoningOn is not null && result.StatusCode is 400 or 422)
        {
            body.Remove("thinking");
            body.Remove("enable_thinking");
            body.Remove("reasoning_effort");
            var retry = await StreamAttemptAsync(baseUrl, apiKey, model, proto, body, maxTokens, timeout, ct);
            if (retry.Error is null) return retry;
        }
        return result;
    }

    public const string CapabilityProbePrompt =
        "请先分步思考，再回答：27×43 等于多少？只输出计算过程和最终数字。";

    /// <summary>
    /// 能力探测用的单次请求：精确发送给定参数，不做自动重试/回退，
    /// 以便区分「参数不被接受（400）」与「参数被接受但思考仍在（强制思考）」。
    /// </summary>
    public static async Task<StreamResult> ProbeOnceAsync(string baseUrl, string apiKey, string model,
        string proto, IReadOnlyList<ModelParamWrite> writes, int maxTokens = 256, int timeout = 90,
        CancellationToken ct = default)
    {
        // 探针统一用 max_tokens（与主流程首轮一致），避免部分兼容网关不认 max_completion_tokens。
        var body = BuildPayload(proto, model, CapabilityProbePrompt, "", maxTokens,
            streamOptions: true, newMaxTokens: false, messages: null,
            reasoningOn: null, reasoningEffort: null);
        foreach (var write in writes)
            ModelCapabilityRegistry.WriteParam(body, write);
        return await StreamAttemptAsync(baseUrl, apiKey, model, proto, body, maxTokens, timeout, ct);
    }

    private static JsonObject BuildPayload(string proto, string model, string? prompt, string system,
        int maxTokens, bool streamOptions, bool newMaxTokens, List<ChatMessage>? messages,
        bool? reasoningOn = null, string? reasoningEffort = null,
        ModelCapability? capability = null, bool cacheControl = false,
        string? cachePrefix = null)
    {
        var list = new JsonArray();
        if (messages is { Count: > 0 })
        {
            foreach (var message in messages)
                list.Add(new JsonObject { ["role"] = message.Role, ["content"] = message.Content });
        }
        else
        {
            // Anthropic 的 system 是顶层字段，不能放进 messages；放进去会被 400 拒绝。
            if (proto == "openai" && !string.IsNullOrWhiteSpace(system))
                list.Add(new JsonObject { ["role"] = "system", ["content"] = system });
            if (proto != "openai" && !string.IsNullOrEmpty(cachePrefix))
            {
                // 热缓存：稳定前缀单独成块并在块尾标 cache_control（Anthropic 显式缓存），
                // 变化尾部放在后面的块里，不进入缓存前缀。
                var blocks = new JsonArray
                {
                    new JsonObject { ["type"] = "text", ["text"] = cachePrefix },
                };
                if (cacheControl && blocks[0] is JsonObject prefixBlock)
                    prefixBlock["cache_control"] = new JsonObject { ["type"] = "ephemeral" };
                blocks.Add(new JsonObject { ["type"] = "text", ["text"] = prompt ?? "" });
                list.Add(new JsonObject { ["role"] = "user", ["content"] = blocks });
            }
            else
            {
                list.Add(new JsonObject
                {
                    ["role"] = "user",
                    ["content"] = (cachePrefix ?? "") + (prompt ?? ""),
                });
            }
        }

        var body = new JsonObject
        {
            ["model"] = model,
            ["stream"] = true,
        };
        if (proto == "openai")
        {
            body["messages"] = list;
            body[newMaxTokens ? "max_completion_tokens" : "max_tokens"] = maxTokens;
            if (streamOptions)
                body["stream_options"] = new JsonObject { ["include_usage"] = true };
        }
        else
        {
            body["max_tokens"] = maxTokens;
            if (cacheControl && list.Count > 0 && list[^1] is JsonObject last &&
                last["content"]?.GetValueKind() == JsonValueKind.String)
            {
                // Anthropic 的缓存是显式的：把最后一个消息块标成 ephemeral，
                // 这样热缓存模式才能真正复用前面的长上下文。
                var text = last["content"]?.GetValue<string>() ?? "";
                last["content"] = new JsonArray(new JsonObject
                {
                    ["type"] = "text",
                    ["text"] = text,
                    ["cache_control"] = new JsonObject { ["type"] = "ephemeral" },
                });
            }
            body["messages"] = list;
            if (messages is not { Count: > 0 } && !string.IsNullOrWhiteSpace(system))
                body["system"] = system;
        }
        ReasoningControl.Apply(body, proto, model, reasoningOn, reasoningEffort, capability);
        return body;
    }

    private static string ExtractDelta(JsonNode node, string proto, out bool isReasoning,
        out string? finishReason)
    {
        isReasoning = false;
        finishReason = null;
        if (proto == "anthropic")
        {
            var type = node["type"]?.GetValue<string>();
            if (type == "message_delta" && node["delta"]?["stop_reason"] is not null)
                finishReason = node["delta"]?["stop_reason"]?.GetValue<string>();
            if (type == "content_block_delta")
            {
                var delta = node["delta"];
                if (delta?["type"]?.GetValue<string>() == "thinking_delta")
                {
                    isReasoning = true;
                    return delta?["thinking"]?.GetValue<string>() ?? "";
                }
                return delta?["text"]?.GetValue<string>() ?? "";
            }
            return "";
        }

        // 末尾的 usage 块常带 "choices":[]，直接取 [0] 会越界
        var choices = node["choices"] as JsonArray;
        if (choices is not { Count: > 0 }) return "";
        var choice = choices[0];
        if (choice?["finish_reason"] is JsonNode fr && fr.GetValueKind() == JsonValueKind.String)
            finishReason = fr.GetValue<string>();
        var deltaNode = choice?["delta"];
        // 不同供应商对思考流的字段名不一致：reasoning_content / reasoning / thinking
        foreach (var name in new[] { "reasoning_content", "reasoning", "thinking" })
        {
            if (deltaNode?[name] is JsonNode r && r.GetValueKind() == JsonValueKind.String)
            {
                isReasoning = true;
                return r.GetValue<string>() ?? "";
            }
        }
        return deltaNode?["content"]?.GetValue<string>() ?? "";
    }

    public static double Percentile(IEnumerable<double> values, double q)
    {
        var list = values.Where(v => !double.IsNaN(v)).OrderBy(v => v).ToList();
        if (list.Count == 0) return double.NaN;
        if (list.Count == 1) return list[0];
        var pos = (list.Count - 1) * q;
        var lo = (int)Math.Floor(pos);
        var hi = (int)Math.Ceiling(pos);
        return list[lo] + (list[hi] - list[lo]) * (pos - lo);
    }

    private static int? ReadInt(JsonNode? node)
    {
        if (node is null) return null;
        try { return node.GetValue<int>(); }
        catch { return int.TryParse(node.ToString(), out var value) ? value : null; }
    }

    public static string Truncate(string text, int length) =>
        text.Length <= length ? text : text[..length] + "…";
}

public sealed class ApiException : Exception
{
    public int StatusCode { get; }
    public ApiException(int statusCode, string body)
        : base($"HTTP {statusCode}: {ApiClient.Truncate(body, 500)}")
    {
        StatusCode = statusCode;
    }
}
