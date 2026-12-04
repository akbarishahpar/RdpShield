using Dinja.ServiceTypes;

namespace RdpShield.Models;

[Configuration(nameof(LoginAnomalyOptions))]
public class LoginAnomalyOptions
{
    public bool Enabled { get; set; } = true;
    public int PValueHistoryLength { get; set; } = 30;
    public double Confidence { get; set; } = 99;
}
