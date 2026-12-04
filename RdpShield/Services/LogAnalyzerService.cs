using System.Diagnostics;
using RdpShield.Models;
using Serilog;

namespace RdpShield.Services;

public class LogAnalyzerService
{
    private readonly StorageService _storageService;
    private readonly JailOptions _jailOptions;
    private readonly LoginAnomalyDetectionService _anomalyDetectionService;
    private readonly EventLog _eventLog;

    public LogAnalyzerService(
        StorageService storageService,
        JailOptions jailOptions,
        LoginAnomalyDetectionService anomalyDetectionService)
    {
        _storageService = storageService;
        _jailOptions = jailOptions;
        _anomalyDetectionService = anomalyDetectionService;
        _eventLog = new EventLog("Security");
        _eventLog.EntryWritten += OnEventWritten;
        _eventLog.EnableRaisingEvents = true;
    }

    public async Task Run()
    {
        Log.Information("Started monitoring RDP service.");

        while (true)
        {
            foreach (var ip in _storageService.GetIpsToUnblock(_jailOptions.KeepSuspectsInJailInSeconds))
            {
                Log.Information("Unblocked `{@ip}`.", ip);
                FirewallManagerService.UnBlock(ip);
            }

            foreach (var ip in _storageService
                         .GetIpsToBlock(_jailOptions.FailedAttemptsToBlockSuspects)
                         .Where(ip => !FirewallManagerService.IsBlocked(ip)))
            {
                Log.Error("Blocked `{@ip}` for {@blockDuration} seconds.", ip, _jailOptions.KeepSuspectsInJailInSeconds);
                FirewallManagerService.Block(ip);
            }

            await Task.Delay(1);
        }
    }

    private void OnEventWritten(object sender, EntryWrittenEventArgs e)
    {
        if (e.Entry.InstanceId != 4624 && e.Entry.InstanceId != 4625)
            return;

        var ip = LogParserService.ExtractIp(e.Entry.Message);
        if (string.IsNullOrEmpty(ip) || !LogParserService.IsRemoteInteractiveLogon(e.Entry.Message))
            return;

        var succeeded = e.Entry.InstanceId == 4624;
        var macAddress = LocalNetworkService.FindMacAddress(ip);

        if (succeeded)
        {
            Log.Information("Detected a successful RDP login attempt from `{@ip}` with MAC `{@macAddress}`.", ip, macAddress ?? "unavailable");
        }
        else
        {
            Log.Warning("Detected a failed RDP login attempt from `{@ip}` with MAC `{@macAddress}`.", ip, macAddress ?? "unavailable");
        }

        var timestampUtc = e.Entry.TimeGenerated.ToUniversalTime();
        _storageService.Report(ip, macAddress, succeeded, timestampUtc);

        if (!succeeded && _anomalyDetectionService.TryDetect(ip, timestampUtc, out var prediction))
        {
            Log.Warning(
                "ML.NET detected an unusual failed-login rate from `{@ip}` (score {@score}, p-value {@pValue}).",
                ip,
                prediction!.Score,
                prediction.PValue);
        }
    }
}