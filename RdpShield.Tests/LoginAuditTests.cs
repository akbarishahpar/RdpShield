using RdpShield.Models;
using RdpShield.Services;

namespace RdpShield.Tests;

public class LoginAuditTests
{
    [Theory]
    [InlineData("Source Network Address: 203.0.113.8", "203.0.113.8")]
    [InlineData("Source Network Address: 2001:db8::8", "2001:db8::8")]
    [InlineData("Source Network Address: 127.0.0.1", "")]
    [InlineData("Source Network Address: -", "")]
    public void ExtractIpAcceptsRemoteIpv4AndIpv6Only(string message, string expected)
    {
        Assert.Equal(expected, LogParserService.ExtractIp(message));
    }

    [Theory]
    [InlineData("Logon Type: 10", true)]
    [InlineData("Logon Type: 3", false)]
    public void DetectsOnlyRemoteInteractiveLogons(string message, bool expected)
    {
        Assert.Equal(expected, LogParserService.IsRemoteInteractiveLogon(message));
    }

    [Fact]
    public void LocalMacLookupIsRestrictedToLocalUnicastAddresses()
    {
        Assert.True(LocalNetworkService.IsLocalNetworkAddress("192.168.1.25"));
        Assert.True(LocalNetworkService.IsLocalNetworkAddress("10.2.3.4"));
        Assert.False(LocalNetworkService.IsLocalNetworkAddress("8.8.8.8"));
        Assert.True(LocalNetworkService.IsUnicastMac("02:11:22:33:44:55"));
        Assert.False(LocalNetworkService.IsUnicastMac("01:11:22:33:44:55"));
    }

    [Fact]
    public void ReportStoresEachAuthenticationOutcomeAsAuditMetadata()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
        using (var storage = StorageService.Open(databasePath))
        {
            storage.Report("203.0.113.8", null, succeeded: false);
            storage.Report("203.0.113.8", null, succeeded: true);

            var attempts = storage.GetLoginAttempts(
                "203.0.113.8",
                DateTime.UtcNow.AddMinutes(-1),
                DateTime.UtcNow.AddMinutes(1));

            Assert.Collection(
                attempts,
                failed =>
                {
                    Assert.False(failed.Succeeded);
                    Assert.Equal("203.0.113.8", failed.Ip);
                    Assert.Equal(DateTimeKind.Utc, failed.TimestampUtc.Kind);
                },
                succeeded =>
                {
                    Assert.True(succeeded.Succeeded);
                    Assert.Null(succeeded.MacAddress);
                });
        }

        File.Delete(databasePath);
    }

    [Fact]
    public void IidModelFlagsAnUnexpectedFailedLoginSpike()
    {
        const string ip = "203.0.113.8";
        var currentMinute = LoginAnomalyDetectionService.FloorToMinute(DateTime.UtcNow);
        var start = currentMinute.AddMinutes(-30);
        var attempts = Enumerable.Range(0, 30)
            .Select(minute => new LoginAttempt
            {
                Ip = ip,
                TimestampUtc = start.AddMinutes(minute),
                Succeeded = true
            })
            .ToList();

        attempts.AddRange(Enumerable.Range(0, 20).Select(_ => new LoginAttempt
        {
            Ip = ip,
            TimestampUtc = currentMinute.AddSeconds(5),
            Succeeded = false
        }));

        var result = IidLoginAnomalyDetector.Detect(attempts, ip, currentMinute, 30, 99);

        Assert.NotNull(result);
        Assert.True(result.IsAnomaly);
    }

    [Fact]
    public void RedirectionPolicyCoversRequestedChannelsWithoutApplyingIt()
    {
        Assert.Equal(
            new[] { "fDisableCdm", "fDisableClip", "fDisableCpm", "fDisablePNPRedir" },
            RdpRedirectionPolicyService.DisabledPolicyValues.Keys.OrderBy(key => key));
        Assert.All(RdpRedirectionPolicyService.DisabledPolicyValues.Values, value => Assert.Equal(1, value));
    }
}
