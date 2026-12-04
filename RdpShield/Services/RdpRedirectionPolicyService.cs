using Microsoft.Win32;
using System.Runtime.Versioning;

namespace RdpShield.Services;

public static class RdpRedirectionPolicyService
{
    private const string PolicyKeyPath = @"SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services";
    private const string BackupKeyPath = @"SOFTWARE\RdpShield\RdpRedirectionPolicyBackup";
    private const string SnapshotCompleteValue = "SnapshotComplete";

    public static IReadOnlyDictionary<string, int> DisabledPolicyValues { get; } =
        new Dictionary<string, int>
        {
            ["fDisableClip"] = 1,
            ["fDisableCdm"] = 1,
            ["fDisableCpm"] = 1,
            ["fDisablePNPRedir"] = 1
        };

    [SupportedOSPlatform("windows")]
    public static void Apply()
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var policy = machine.CreateSubKey(PolicyKeyPath, writable: true)
            ?? throw new InvalidOperationException("Could not open the RDP policy registry key.");

        using (var backup = machine.CreateSubKey(BackupKeyPath, writable: true)
               ?? throw new InvalidOperationException("Could not open the RdpShield policy backup key."))
        {
            if (backup.GetValue(SnapshotCompleteValue) is null)
            {
                foreach (var name in DisabledPolicyValues.Keys)
                {
                    var value = policy.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    backup.SetValue($"WasPresent_{name}", value is null ? 0 : 1, RegistryValueKind.DWord);
                    if (value is not null)
                    {
                        backup.SetValue($"OriginalKind_{name}", (int)policy.GetValueKind(name), RegistryValueKind.DWord);
                        backup.SetValue($"OriginalValue_{name}", value, policy.GetValueKind(name));
                    }
                }

                backup.SetValue(SnapshotCompleteValue, 1, RegistryValueKind.DWord);
            }
        }

        foreach (var (name, value) in DisabledPolicyValues)
            policy.SetValue(name, value, RegistryValueKind.DWord);
    }

    [SupportedOSPlatform("windows")]
    public static void Restore()
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var backup = machine.OpenSubKey(BackupKeyPath, writable: true)
            ?? throw new InvalidOperationException("No saved RdpShield RDP policy state was found.");

        if (backup.GetValue(SnapshotCompleteValue) is null)
            throw new InvalidOperationException("The saved RdpShield RDP policy state is incomplete.");

        using var policy = machine.CreateSubKey(PolicyKeyPath, writable: true)
            ?? throw new InvalidOperationException("Could not open the RDP policy registry key.");

        foreach (var name in DisabledPolicyValues.Keys)
        {
            if (Convert.ToInt32(backup.GetValue($"WasPresent_{name}", 0)) == 0)
            {
                policy.DeleteValue(name, throwOnMissingValue: false);
                continue;
            }

            var kind = (RegistryValueKind)Convert.ToInt32(backup.GetValue($"OriginalKind_{name}"));
            var value = backup.GetValue($"OriginalValue_{name}", null, RegistryValueOptions.DoNotExpandEnvironmentNames)
                ?? throw new InvalidOperationException($"The saved original value for {name} is missing.");
            policy.SetValue(name, value, kind);
        }

        backup.Dispose();
        machine.DeleteSubKeyTree(BackupKeyPath, throwOnMissingSubKey: false);
    }
}
