using Microsoft.ML;
using Microsoft.ML.Data;
using RdpShield.Models;
using Dinja.ServiceTypes;
using System.Collections.Concurrent;

namespace RdpShield.Services;

[Singleton]
public sealed class LoginAnomalyDetectionService
{
    private readonly StorageService _storageService;
    private readonly LoginAnomalyOptions _options;
    private readonly DateTime _monitorStartedUtc;
    private readonly ConcurrentDictionary<string, long> _lastReportedMinuteByIp = new(StringComparer.Ordinal);

    public LoginAnomalyDetectionService(StorageService storageService, LoginAnomalyOptions options)
    {
        if (options.PValueHistoryLength < 2)
            throw new ArgumentOutOfRangeException(nameof(options.PValueHistoryLength), "At least two history intervals are required.");
        if (options.Confidence is <= 0 or >= 100)
            throw new ArgumentOutOfRangeException(nameof(options.Confidence), "Confidence must be greater than 0 and less than 100.");

        _storageService = storageService;
        _options = options;
        _monitorStartedUtc = DateTime.UtcNow;
    }

    public bool TryDetect(string ip, DateTime nowUtc, out LoginAnomalyPrediction? prediction)
    {
        prediction = null;
        if (!_options.Enabled)
            return false;

        if (nowUtc < _monitorStartedUtc.AddMinutes(_options.PValueHistoryLength))
            return false;

        var currentMinute = FloorToMinute(nowUtc);
        var start = currentMinute.AddMinutes(-_options.PValueHistoryLength);
        var attempts = _storageService.GetLoginAttempts(ip, start, currentMinute.AddMinutes(1));
        prediction = IidLoginAnomalyDetector.Detect(
            attempts,
            ip,
            currentMinute,
            _options.PValueHistoryLength,
            _options.Confidence);

        if (prediction?.IsAnomaly != true)
            return false;

        var currentTicks = currentMinute.Ticks;
        while (true)
        {
            if (_lastReportedMinuteByIp.TryGetValue(ip, out var previousTicks))
            {
                if (previousTicks >= currentTicks)
                    return false;
                if (_lastReportedMinuteByIp.TryUpdate(ip, currentTicks, previousTicks))
                    return true;
            }
            else if (_lastReportedMinuteByIp.TryAdd(ip, currentTicks))
            {
                return true;
            }
        }
    }

    public static DateTime FloorToMinute(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
        return new DateTime(utc.Ticks - utc.Ticks % TimeSpan.TicksPerMinute, DateTimeKind.Utc);
    }
}

public sealed class LoginAnomalyPrediction
{
    public bool IsAnomaly { get; init; }
    public double Score { get; init; }
    public double PValue { get; init; }
}

public static class IidLoginAnomalyDetector
{
    private sealed class MinuteCount
    {
        public float FailedAttempts { get; init; }
    }

    private sealed class SpikePrediction
    {
        [ColumnName("Prediction")]
        [VectorType(3)]
        public double[] Values { get; init; } = [];
    }

    public static LoginAnomalyPrediction? Detect(
        IEnumerable<LoginAttempt> attempts,
        string ip,
        DateTime currentMinuteUtc,
        int historyLength,
        double confidence)
    {
        if (historyLength < 2)
            throw new ArgumentOutOfRangeException(nameof(historyLength), "History must be at least 2.");
        if (confidence is <= 0 or >= 100)
            throw new ArgumentOutOfRangeException(nameof(confidence), "Confidence must be greater than 0 and less than 100.");

        var start = currentMinuteUtc.AddMinutes(-historyLength);
        var failureCounts = attempts
            .Where(attempt => attempt.Ip == ip && !attempt.Succeeded)
            .Where(attempt => attempt.TimestampUtc >= start && attempt.TimestampUtc < currentMinuteUtc.AddMinutes(1))
            .GroupBy(attempt => LoginAnomalyDetectionService.FloorToMinute(attempt.TimestampUtc))
            .ToDictionary(group => group.Key, group => group.Count());

        var observations = Enumerable.Range(0, historyLength + 1)
            .Select(offset => new MinuteCount
            {
                FailedAttempts = failureCounts.GetValueOrDefault(start.AddMinutes(offset))
            })
            .ToArray();

        var ml = new MLContext(seed: 1);
        var data = ml.Data.LoadFromEnumerable(observations);
        var pipeline = ml.Transforms.DetectIidSpike(
            outputColumnName: "Prediction",
            inputColumnName: nameof(MinuteCount.FailedAttempts),
            confidence: confidence,
            pvalueHistoryLength: historyLength);

        var scored = pipeline.Fit(data).Transform(data);
        var latest = ml.Data.CreateEnumerable<SpikePrediction>(scored, reuseRowObject: false).Last().Values;
        if (latest.Length < 3)
            throw new InvalidOperationException("ML.NET returned an invalid spike prediction.");

        return new LoginAnomalyPrediction
        {
            IsAnomaly = latest[0] == 1,
            Score = latest[1],
            PValue = latest[2]
        };
    }
}
