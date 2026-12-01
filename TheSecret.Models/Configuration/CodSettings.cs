namespace TheSecret.Models.Configuration;

public sealed class CodSettings
{
    public bool Enabled { get; set; } = true;
    public decimal? MaximumOrderAmount { get; set; }
    public decimal MinimumOrderAmount { get; set; }
    public decimal Surcharge { get; set; }
    public string[] AllowedDeliveryOptions { get; set; } = [];
    public int[] ExcludedProductIds { get; set; } = [];
    public int[] AllowedBranchIds { get; set; } = [];
    public string[] AllowedCities { get; set; } = [];
}
