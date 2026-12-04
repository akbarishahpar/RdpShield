using LiteDB;

namespace RdpShield.Models;

public class LoginAttempt
{
    [BsonId]
    public int Id { get; set; }

    public string Ip { get; set; } = string.Empty;
    public long TimestampUtcTicks { get; set; }

    [BsonIgnore]
    public DateTime TimestampUtc
    {
        get => new(TimestampUtcTicks, DateTimeKind.Utc);
        set => TimestampUtcTicks = value.ToUniversalTime().Ticks;
    }

    public bool Succeeded { get; set; }
    public string? MacAddress { get; set; }
}
