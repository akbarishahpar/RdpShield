using System.Text.RegularExpressions;
using System.Net;

namespace RdpShield.Services;

public static class LogParserService
{
    public static string ExtractIp(string message)
    {
        var match = Regex.Match(message, @"Source Network Address:\s+([^\s\r\n]+)");
        if (!match.Success || !IPAddress.TryParse(match.Groups[1].Value, out var address) || IPAddress.IsLoopback(address))
            return string.Empty;

        return address.ToString();
    }

    public static bool IsRemoteInteractiveLogon(string message)
    {
        return Regex.IsMatch(message, @"Logon Type:\s*10\b");
    }
}