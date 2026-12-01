using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheSecret.Models.Configuration;
using TheSecret.Data.Context;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class DeliveryRoutingService(
    ApplicationDbContext db,
    IOptions<DeliveryRoutingSettings> options) : IDeliveryRoutingService
{
    private readonly DeliveryRoutingSettings settings = options.Value;

    // Verified coordinates for major towns and cities (latitude, longitude)
    private static readonly Dictionary<string, (decimal Lat, decimal Lon)> KnownLocations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Colombo"] = (6.9271m, 79.8612m),
        ["Colombo 01"] = (6.9344m, 79.8428m),
        ["Fort"] = (6.9344m, 79.8428m),
        ["Colombo 02"] = (6.9218m, 79.8535m),
        ["Slave Island"] = (6.9218m, 79.8535m),
        ["Colombo 03"] = (6.9034m, 79.8530m),
        ["Kollupitiya"] = (6.9034m, 79.8530m),
        ["Colombo 04"] = (6.8914m, 79.8570m),
        ["Bambalapitiya"] = (6.8914m, 79.8570m),
        ["Colombo 05"] = (6.8833m, 79.8667m),
        ["Havelock Town"] = (6.8833m, 79.8667m),
        ["Colombo 06"] = (6.8722m, 79.8611m),
        ["Wellawatte"] = (6.8722m, 79.8611m),
        ["Colombo 07"] = (6.9111m, 79.8647m),
        ["Cinnamon Gardens"] = (6.9111m, 79.8647m),
        ["Dehiwala"] = (6.8511m, 79.8653m),
        ["Mount Lavinia"] = (6.8389m, 79.8647m),
        ["Moratuwa"] = (6.7730m, 79.8816m),
        ["Nugegoda"] = (6.8649m, 79.8997m),
        ["Maharagama"] = (6.8480m, 79.9265m),
        ["Kottawa"] = (6.8414m, 79.9654m),
        ["Battaramulla"] = (6.8986m, 79.9222m),
        ["Malabe"] = (6.9042m, 79.9547m),
        ["Kaduwela"] = (6.9333m, 79.9833m),
        ["Kurunegala"] = (7.4863m, 80.3623m),
        ["Kandy"] = (7.2906m, 80.6337m),
        ["Peradeniya"] = (7.2599m, 80.5974m),
        ["Katugastota"] = (7.3200m, 80.6200m),
        ["Gampaha"] = (7.0840m, 79.9946m),
        ["Negombo"] = (7.2008m, 79.8736m),
        ["Wattala"] = (6.9906m, 79.8917m),
        ["Ja-Ela"] = (7.0750m, 79.8917m),
        ["Kadawatha"] = (7.0017m, 79.9533m),
        ["Kiribathgoda"] = (6.9806m, 79.9292m),
        ["Kelaniya"] = (6.9553m, 79.9222m),
        ["Kalutara"] = (6.5854m, 79.9607m),
        ["Panadura"] = (6.7133m, 79.9075m),
        ["Galle"] = (6.0535m, 80.2210m),
        ["Matara"] = (5.9549m, 80.5550m),
        ["Anuradhapura"] = (8.3114m, 80.4037m),
        ["Jaffna"] = (9.6615m, 80.0255m),
        ["Ratnapura"] = (6.6828m, 80.4037m),
        ["Badulla"] = (6.9934m, 81.0550m)
    };

    public async Task<DeliveryLocation> ResolveLocationAsync(
        int? addressId,
        int? userId,
        string? district,
        string? city,
        string? addressLine,
        decimal? latitude,
        decimal? longitude)
    {
        var location = new DeliveryLocation
        {
            AddressId = addressId,
            District = district?.Trim(),
            City = city?.Trim(),
            AddressLine = addressLine?.Trim(),
            Latitude = latitude,
            Longitude = longitude
        };

        if (addressId.HasValue)
        {
            var query = db.Addresses.AsNoTracking().Where(a => a.Id == addressId.Value);
            if (userId.HasValue) query = query.Where(a => a.UserId == userId.Value);
            var saved = await query.SingleOrDefaultAsync();
            if (saved is not null)
            {
                location.District ??= saved.District;
                location.City ??= saved.City;
                location.AddressLine ??= saved.AddressLine1;
                location.Latitude ??= saved.Latitude;
                location.Longitude ??= saved.Longitude;
            }
        }

        // If coordinates still missing, try geocoding city/town or known landmarks
        if (!location.HasCoordinates)
        {
            if (!string.IsNullOrWhiteSpace(location.City) && KnownLocations.TryGetValue(location.City, out var coords))
            {
                location.Latitude = coords.Lat;
                location.Longitude = coords.Lon;
            }
            else if (!string.IsNullOrWhiteSpace(location.AddressLine))
            {
                foreach (var (name, c) in KnownLocations)
                {
                    if (location.AddressLine.Contains(name, StringComparison.OrdinalIgnoreCase))
                    {
                        location.Latitude = c.Lat;
                        location.Longitude = c.Lon;
                        break;
                    }
                }
            }
        }

        return location;
    }

    public Task<DeliveryDistanceResult> CalculateDistanceAsync(Branch branch, DeliveryLocation destination)
    {
        var branchLat = branch.Latitude;
        var branchLon = branch.Longitude;

        if (!branchLat.HasValue || !branchLon.HasValue)
        {
            if (KnownLocations.TryGetValue(branch.City, out var coords))
            {
                branchLat = coords.Lat;
                branchLon = coords.Lon;
            }
        }

        if (!branchLat.HasValue || !branchLon.HasValue)
        {
            return Task.FromResult(new DeliveryDistanceResult
            {
                IsRouteAvailable = false,
                DistanceKm = null,
                Provider = settings.Provider,
                Message = $"Branch '{branch.Name}' does not have verified coordinates."
            });
        }

        if (!destination.HasCoordinates)
        {
            return Task.FromResult(new DeliveryDistanceResult
            {
                IsRouteAvailable = false,
                DistanceKm = null,
                Provider = settings.Provider,
                Message = "District alone is insufficient for exact road distance. Provide town, delivery address, or map pin."
            });
        }

        var straightDistance = Haversine((double)branchLat.Value, (double)branchLon.Value,
                                         (double)destination.Latitude!.Value, (double)destination.Longitude!.Value);

        var roadFactor = settings.RoadFactor > 0 ? settings.RoadFactor : 1.3m;
        var roadDistance = straightDistance == 0 ? 0m : Math.Round((decimal)straightDistance * roadFactor, 2, MidpointRounding.AwayFromZero);

        return Task.FromResult(new DeliveryDistanceResult
        {
            IsRouteAvailable = true,
            DistanceKm = roadDistance,
            Provider = settings.Provider,
            Message = null
        });
    }

    private static double Haversine(double lat1, double lon1, double lat2, double lon2)
    {
        if (Math.Abs(lat1 - lat2) < 0.0000001 && Math.Abs(lon1 - lon2) < 0.0000001)
            return 0.0;

        const double R = 6371.0; // Earth radius in km
        var dLat = (lat2 - lat1) * Math.PI / 180.0;
        var dLon = (lon2 - lon1) * Math.PI / 180.0;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return R * c;
    }
}
