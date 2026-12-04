using Dinja.ServiceTypes;
using LiteDB;
using RdpShield.Models;

namespace RdpShield.Services;

[Singleton]
public class StorageService : IDisposable
{
    private readonly LiteDatabase _db;
    private readonly ILiteCollection<Suspect> _suspects;
    private readonly ILiteCollection<LoginAttempt> _loginAttempts;

    public StorageService() : this("Jail.db")
    {
    }

    private StorageService(string databasePath)
    {
        _db = new LiteDatabase(databasePath);
        _suspects = _db.GetCollection<Suspect>("Suspects");
        _loginAttempts = _db.GetCollection<LoginAttempt>("LoginAttempts");
    }

    public static StorageService Open(string databasePath) => new(databasePath);

    public void Report(string ip, string? macAddress, bool succeeded, DateTime? timestampUtc = null)
    {
        var now = DateTime.UtcNow;
        _loginAttempts.Insert(new LoginAttempt
        {
            Ip = ip,
            MacAddress = macAddress,
            TimestampUtc = (timestampUtc ?? now).ToUniversalTime(),
            Succeeded = succeeded
        });

        // Looking up related prisoner
        var prisoner = _suspects.Query()
            .Where(x => x.Ip == ip)
            .SingleOrDefault();

        if (prisoner == null) // Insert a new prisoner if the ip was a new one
        {
            _suspects.Insert(new Suspect
            {
                Ip = ip,
                MacAddress = macAddress,
                CreatedOn = now,
                ModifiedOn = now,
                Failures = succeeded ? 0 : 1,
                Successes = succeeded ? 1 : 0,
                LastOutcome = succeeded ? "Success" : "Failure",
                LastAttemptOn = now
            });
        }
        else // Update failures count if it has a history
        {
            if (succeeded)
                prisoner.Successes++;
            else
                prisoner.Failures++;

            if (!string.IsNullOrEmpty(macAddress))
                prisoner.MacAddress = macAddress;

            prisoner.ModifiedOn = now;
            prisoner.LastAttemptOn = now;
            prisoner.LastOutcome = succeeded ? "Success" : "Failure";
            _suspects.Update(prisoner.Ip, prisoner);
        }
    }

    public List<LoginAttempt> GetLoginAttempts(string ip, DateTime fromUtc, DateTime toUtc)
    {
        var fromTicks = fromUtc.ToUniversalTime().Ticks;
        var toTicks = toUtc.ToUniversalTime().Ticks;
        return _loginAttempts.Find(attempt =>
                attempt.Ip == ip &&
                attempt.TimestampUtcTicks >= fromTicks &&
                attempt.TimestampUtcTicks < toTicks)
            .OrderBy(attempt => attempt.TimestampUtc)
            .ToList();
    }

    public List<string> GetIpsToUnblock(int threshold)
    {
        // Fetching expired ips
        var to = DateTime.Now.AddSeconds(-threshold);
        var expiredIps = _suspects.Query()
            .Where(x => x.ModifiedOn < to)
            .Select(x => x.Ip)
            .ToList();

        // Removing duplicate ips
        expiredIps = expiredIps.Distinct().ToList();

        // Deleting expired ips
        _suspects.DeleteMany(x => expiredIps.Contains(x.Ip));

        return expiredIps;
    }

    public List<string> GetIpsToBlock(int threshold)
    {
        var ipsToBlock = _suspects.Query()
            .Where(x => x.Failures >= threshold)
            .Select(x => x.Ip)
            .ToList();

        return ipsToBlock.Distinct().ToList();
    }

    public void Dispose()
    {
        _db.Dispose();
    }
}