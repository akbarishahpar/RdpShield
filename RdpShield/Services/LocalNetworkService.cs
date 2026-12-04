using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace RdpShield.Services;

public static class LocalNetworkService
{
    public static bool IsLocalNetworkAddress(string ip)
    {
        if (!IPAddress.TryParse(ip, out var address) || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            return false;

        var bytes = address.GetAddressBytes();
        return bytes[0] == 10
            || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
            || (bytes[0] == 192 && bytes[1] == 168)
            || (bytes[0] == 169 && bytes[1] == 254);
    }

    public static string? FindMacAddress(string ip)
    {
        if (!IsLocalNetworkAddress(ip))
            return null;

        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "arp.exe",
                Arguments = "-a",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        foreach (var line in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var match = Regex.Match(
                line,
                @"^\s*" + Regex.Escape(ip) +
                @"\s+([0-9a-fA-F]{2}(?:-[0-9a-fA-F]{2}){5})\s+",
                RegexOptions.IgnoreCase);

            if (!match.Success)
                continue;

            var mac = match.Groups[1].Value.Replace('-', ':').ToUpperInvariant();
            if (IsUnicastMac(mac))
                return mac;
        }

        return null;
    }

    public static bool IsUnicastMac(string mac)
    {
        if (!Regex.IsMatch(mac, @"^(?:[0-9A-F]{2}:){5}[0-9A-F]{2}$"))
            return false;

        var firstByte = byte.Parse(mac.Split(':')[0], NumberStyles.HexNumber);
        return (firstByte & 0x01) == 0;
    }
}
