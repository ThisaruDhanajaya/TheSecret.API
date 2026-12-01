namespace TheSecret.Models.Configuration;

public sealed class DeliveryRoutingSettings
{
    public string Provider { get; set; } = "DirectRoad";
    public decimal RoadFactor { get; set; } = 1.3m;
    public string? OsrmUrl { get; set; }
    public string? GoogleApiKey { get; set; }
}
