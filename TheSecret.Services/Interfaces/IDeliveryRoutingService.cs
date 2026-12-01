using TheSecret.Models.Entities;

namespace TheSecret.Services.Interfaces;

public sealed class DeliveryLocation
{
    public int? AddressId { get; set; }
    public string? District { get; set; }
    public string? City { get; set; }
    public string? AddressLine { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool HasCoordinates => Latitude.HasValue && Longitude.HasValue;
}

public sealed class DeliveryDistanceResult
{
    public bool IsRouteAvailable { get; set; }
    public decimal? DistanceKm { get; set; }
    public string? Provider { get; set; }
    public string? Message { get; set; }
}

public interface IDeliveryRoutingService
{
    Task<DeliveryLocation> ResolveLocationAsync(
        int? addressId,
        int? userId,
        string? district,
        string? city,
        string? addressLine,
        decimal? latitude,
        decimal? longitude);

    Task<DeliveryDistanceResult> CalculateDistanceAsync(
        Branch branch,
        DeliveryLocation destination);
}
