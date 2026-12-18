using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Numerics;
using System.Text.RegularExpressions;

namespace MultimodalTool.Core;

/// <summary>连接失败时用的只读网络诊断：网卡、路由表、目标实际走的出口。</summary>
public static class NetworkDiagnostics
{
    public sealed record AdapterInfo(
        string Name, string Description, string Status, IReadOnlyList<string> Subnets, bool IsVpn)
    {
        public bool IsConnected { get; init; }
    }

    public sealed record RouteEntry(
        IPAddress Destination, IPAddress Mask, string Gateway, string Interface, int Metric)
    {
        public int PrefixLength => PrefixOf(Mask);
        public override string ToString()
            => Loc.F("{0}/{1} → {2}（{3}）", "{0}/{1} → {2} ({3})",
                Destination, PrefixLength, Gateway.Length > 0 ? Gateway : Loc.T("在链路上", "on-link"), Interface);
    }

    private static readonly Regex VpnPattern = new(
        "wireguard|openvpn|tap[- ]?windows|tun|sangfor|easyconnect|atrust|secoclient|svn adapter|ppp|vpn",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool IsVpnAdapter(string name, string description)
        => VpnPattern.IsMatch((name ?? "") + " " + (description ?? ""));

    public static IReadOnlyList<AdapterInfo> GetAdapters()
    {
        var list = new List<AdapterInfo>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                var subnets = new List<string>();
                try
                {
                    foreach (var address in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (address.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        subnets.Add($"{address.Address}/{address.PrefixLength}");
                    }
                }
                catch
                {
                    // 部分虚拟网卡取地址会抛异常，忽略即可
                }
                var status = nic.OperationalStatus switch
                {
                    OperationalStatus.Up => Loc.T("已连接", "Connected"),
                    OperationalStatus.Down => Loc.T("已断开", "Disconnected"),
                    _ => nic.OperationalStatus.ToString(),
                };
                list.Add(new AdapterInfo(nic.Name, nic.Description, status, subnets,
                    IsVpnAdapter(nic.Name, nic.Description))
                {
                    IsConnected = nic.OperationalStatus == OperationalStatus.Up,
                });
            }
        }
        catch
        {
            // 诊断失败不影响主流程
        }
        return list;
    }

    /// <summary>解析 `route print -4`，做最长前缀匹配，找出目标地址真正走的出口。</summary>
    public static RouteEntry? FindBestRoute(IPAddress target)
    {
        if (target.AddressFamily != AddressFamily.InterNetwork) return null;
        var value = ToUInt32(target);
        RouteEntry? best = null;
        var bestPrefix = -1;
        foreach (var line in ReadRouteTable())
        {
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 4) continue;
            if (!IPAddress.TryParse(parts[0], out var destination) ||
                !IPAddress.TryParse(parts[1], out var mask))
                continue;
            if (!IPAddress.TryParse(parts[3], out _)) continue;
            var prefix = PrefixOf(mask);
            if (prefix < bestPrefix) continue;
            if ((value & ToUInt32(mask)) != (ToUInt32(destination) & ToUInt32(mask))) continue;

            var gateway = IPAddress.TryParse(parts[2], out _) ? parts[2] : "";
            var metric = parts.Length > 4 && int.TryParse(parts[4], out var m) ? m : 0;
            if (prefix == bestPrefix && best is not null && metric >= best.Metric) continue;
            best = new RouteEntry(destination, mask, gateway, parts[3], metric);
            bestPrefix = prefix;
        }
        return best;
    }

    private static IEnumerable<string> ReadRouteTable()
    {
        string output;
        try
        {
            var psi = new ProcessStartInfo("route.exe", "print -4")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var process = Process.Start(psi);
            if (process is null) yield break;
            output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(4000);
        }
        catch
        {
            yield break;
        }
        foreach (var line in output.Split('\n'))
            yield return line.TrimEnd('\r');
    }

    public static string? AdapterNameForInterface(string interfaceIp)
    {
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                foreach (var address in nic.GetIPProperties().UnicastAddresses)
                {
                    if (address.Address.AddressFamily == AddressFamily.InterNetwork &&
                        address.Address.ToString() == interfaceIp)
                        return $"{nic.Name}（{nic.Description}）";
                }
            }
        }
        catch
        {
        }
        return null;
    }

    private static uint ToUInt32(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
    }

    private static int PrefixOf(IPAddress mask)
    {
        var count = 0;
        foreach (var b in mask.GetAddressBytes()) count += BitOperations.PopCount(b);
        return count;
    }
}
