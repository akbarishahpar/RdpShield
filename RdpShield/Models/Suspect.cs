using LiteDB;

namespace RdpShield.Models;

public class Suspect
{
    [BsonId] public string Ip { get; set; } = string.Empty;
    public string? MacAddress { get; set; }
    public DateTime CreatedOn { get; set; }
    public DateTime ModifiedOn { get; set; }
    public int Failures { get; set; }
    public int Successes { get; set; }
    public string LastOutcome { get; set; } = string.Empty;
    public DateTime LastAttemptOn { get; set; }
}