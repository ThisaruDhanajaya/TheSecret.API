using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheSecret.Models.Configuration;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Checkout;
using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class BranchDeliveryPricingService(
    ApplicationDbContext db,
    TimeProvider clock,
    IDeliveryRoutingService routingService,
    IDeliveryOptionsService deliveryOptionsService,
    IOptions<DeliverySchedulingSettings> schedulingOptions) : IBranchDeliveryPricingService
{
    private static readonly string[] ServiceTypes = ["Standard", "SameDay", "Scheduled", "Surprise"];
    private readonly TimeZoneInfo timeZone = TimeZoneInfo.FindSystemTimeZoneById(schedulingOptions.Value.TimeZoneId);

    public async Task<IReadOnlyList<BranchDeliveryRuleResponse>> GetRulesAsync(int branchId)
    {
        await EnsureBranchExistsAsync(branchId);
        var rules = await db.BranchDeliveryRules.AsNoTracking()
            .Include(r => r.Zones)
            .Where(r => r.BranchId == branchId && !r.IsDeleted)
            .OrderBy(r => r.ServiceType)
            .ToListAsync();

        return rules.Select(MapRuleResponse).ToList();
    }

    public async Task<BranchDeliveryRuleResponse?> GetRuleByIdAsync(int branchId, int ruleId)
    {
        await EnsureBranchExistsAsync(branchId);
        var rule = await db.BranchDeliveryRules.AsNoTracking()
            .Include(r => r.Zones)
            .SingleOrDefaultAsync(r => r.BranchId == branchId && r.Id == ruleId && !r.IsDeleted);

        return rule is null ? null : MapRuleResponse(rule);
    }

    public async Task<BranchDeliveryRuleResponse> CreateRuleAsync(int branchId, BranchDeliveryRuleRequest request)
    {
        ValidateRequest(request);
        await EnsureBranchExistsAsync(branchId);

        var serviceType = request.ServiceType.Trim();
        if (await db.BranchDeliveryRules.AnyAsync(r => r.BranchId == branchId && r.ServiceType == serviceType && !r.IsDeleted))
            throw ApiException.Conflict($"A delivery pricing rule for '{serviceType}' already exists at this branch.");

        var rule = new BranchDeliveryRule
        {
            BranchId = branchId,
            ServiceType = serviceType,
            IsEnabled = request.IsEnabled,
            PricingMethod = request.PricingMethod,
            FlatFee = request.FlatFee,
            BaseFee = request.BaseFee,
            FeePerKm = request.FeePerKm,
            MaximumDistanceKm = request.MaximumDistanceKm,
            MinimumPreparationHours = request.MinimumPreparationHours,
            AvailableDays = request.AvailableDays,
            WindowStartMinute = request.WindowStartMinute,
            WindowEndMinute = request.WindowEndMinute,
            SlotMinutes = request.SlotMinutes,
            SameDayCutoffTime = request.SameDayCutoffTime,
            MaxDailyOrders = request.MaxDailyOrders,
            IsDeleted = false,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };

        if (request.Zones is { Count: > 0 })
        {
            foreach (var z in request.Zones)
            {
                ValidateRequest(z);
                rule.Zones.Add(new BranchDeliveryZone
                {
                    District = z.District.Trim(),
                    Town = z.Town?.Trim(),
                    Fee = z.Fee,
                    MaximumDistanceKm = z.MaximumDistanceKm,
                    IsActive = z.IsActive
                });
            }
        }

        db.BranchDeliveryRules.Add(rule);
        await db.SaveChangesAsync();
        return MapRuleResponse(rule);
    }

    public async Task<BranchDeliveryRuleResponse> UpdateRuleAsync(int branchId, int ruleId, BranchDeliveryRuleRequest request)
    {
        ValidateRequest(request);
        await EnsureBranchExistsAsync(branchId);

        var rule = await db.BranchDeliveryRules.Include(r => r.Zones)
            .SingleOrDefaultAsync(r => r.BranchId == branchId && r.Id == ruleId && !r.IsDeleted)
            ?? throw ApiException.Missing("Branch delivery pricing rule not found.");

        var serviceType = request.ServiceType.Trim();
        if (rule.ServiceType != serviceType && await db.BranchDeliveryRules.AnyAsync(r => r.BranchId == branchId && r.ServiceType == serviceType && r.Id != ruleId && !r.IsDeleted))
            throw ApiException.Conflict($"Another pricing rule for '{serviceType}' already exists at this branch.");

        rule.ServiceType = serviceType;
        rule.IsEnabled = request.IsEnabled;
        rule.PricingMethod = request.PricingMethod;
        rule.FlatFee = request.FlatFee;
        rule.BaseFee = request.BaseFee;
        rule.FeePerKm = request.FeePerKm;
        rule.MaximumDistanceKm = request.MaximumDistanceKm;
        rule.MinimumPreparationHours = request.MinimumPreparationHours;
        rule.AvailableDays = request.AvailableDays;
        rule.WindowStartMinute = request.WindowStartMinute;
        rule.WindowEndMinute = request.WindowEndMinute;
        rule.SlotMinutes = request.SlotMinutes;
        rule.SameDayCutoffTime = request.SameDayCutoffTime;
        rule.MaxDailyOrders = request.MaxDailyOrders;

        if (request.Zones != null)
        {
            db.BranchDeliveryZones.RemoveRange(rule.Zones);
            rule.Zones.Clear();
            foreach (var z in request.Zones)
            {
                ValidateRequest(z);
                rule.Zones.Add(new BranchDeliveryZone
                {
                    District = z.District.Trim(),
                    Town = z.Town?.Trim(),
                    Fee = z.Fee,
                    MaximumDistanceKm = z.MaximumDistanceKm,
                    IsActive = z.IsActive
                });
            }
        }

        await db.SaveChangesAsync();
        return MapRuleResponse(rule);
    }

    public async Task<bool> UpdateRuleStatusAsync(int branchId, int ruleId, bool isEnabled)
    {
        var rule = await db.BranchDeliveryRules
            .SingleOrDefaultAsync(r => r.BranchId == branchId && r.Id == ruleId && !r.IsDeleted);
        if (rule is null) return false;

        rule.IsEnabled = isEnabled;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteRuleAsync(int branchId, int ruleId)
    {
        var rule = await db.BranchDeliveryRules
            .SingleOrDefaultAsync(r => r.BranchId == branchId && r.Id == ruleId && !r.IsDeleted);
        if (rule is null) return false;

        var isReferenced = await db.Orders.AnyAsync(o => o.DeliveryRuleId == ruleId);
        if (isReferenced)
        {
            rule.IsDeleted = true;
            rule.IsEnabled = false;
        }
        else
        {
            db.BranchDeliveryRules.Remove(rule);
        }

        await db.SaveChangesAsync();
        return true;
    }

    public async Task<BranchDeliveryZoneResponse> AddZoneAsync(int branchId, int ruleId, BranchDeliveryZoneRequest request)
    {
        ValidateRequest(request);
        var rule = await db.BranchDeliveryRules.Include(r => r.Zones)
            .SingleOrDefaultAsync(r => r.BranchId == branchId && r.Id == ruleId && !r.IsDeleted)
            ?? throw ApiException.Missing("Branch delivery pricing rule not found.");

        var zone = new BranchDeliveryZone
        {
            BranchDeliveryRuleId = ruleId,
            District = request.District.Trim(),
            Town = request.Town?.Trim(),
            Fee = request.Fee,
            MaximumDistanceKm = request.MaximumDistanceKm,
            IsActive = request.IsActive
        };

        db.BranchDeliveryZones.Add(zone);
        await db.SaveChangesAsync();
        return new BranchDeliveryZoneResponse(zone.Id, zone.BranchDeliveryRuleId, zone.District, zone.Town, zone.Fee, zone.MaximumDistanceKm, zone.IsActive);
    }

    public async Task<bool> DeleteZoneAsync(int branchId, int ruleId, int zoneId)
    {
        var zone = await db.BranchDeliveryZones
            .SingleOrDefaultAsync(z => z.Id == zoneId && z.BranchDeliveryRuleId == ruleId && z.BranchDeliveryRule.BranchId == branchId);
        if (zone is null) return false;

        db.BranchDeliveryZones.Remove(zone);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<FulfilmentOptionsResponse> GetFulfilmentOptionsAsync(
        int userId,
        int? productId,
        DateOnly? date,
        int? addressId,
        string? district,
        string? city,
        string? addressLine,
        decimal? latitude,
        decimal? longitude,
        int? selectedBranchId,
        int[]? cartItemIds = null,
        int quantity = 1)
    {
        if (quantity is < 1 or > 100) throw ApiException.Invalid("Quantity must be between 1 and 100.");
        var quantities = productId.HasValue
            ? new Dictionary<int, int> { [productId.Value] = quantity }
            : await db.CartItems.Where(i => i.Cart.UserId == userId && (cartItemIds == null || cartItemIds.Contains(i.Id)))
                .GroupBy(i => i.ProductId).Select(g => new { ProductId = g.Key, Quantity = g.Sum(i => i.Quantity) })
                .ToDictionaryAsync(i => i.ProductId, i => i.Quantity);

        if (quantities.Count == 0)
            return new FulfilmentOptionsResponse { Message = "Your cart is empty." };

        var store = await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1);
        if (store is { IsStoreOpen: false })
            return new FulfilmentOptionsResponse { Message = "The store is not accepting orders right now." };

        var now = clock.GetUtcNow().UtcDateTime;
        var today = LocalDate(now);
        var targetDate = date ?? today;
        if (targetDate < today || targetDate > today.AddDays(180))
            throw ApiException.Invalid("Choose a date within the next 180 days.");

        var productIds = quantities.Keys.ToArray();
        var products = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).ToListAsync();
        if (products.Count != productIds.Length)
            throw ApiException.Missing("Product not found.");

        if (products.Any(p => !p.IsActive || p.Price <= 0 || (p.IsPerishable && p.ExpiresAt.HasValue && p.ExpiresAt <= now)))
            return new FulfilmentOptionsResponse { Message = "One or more products are unavailable or expired." };

        var destination = await routingService.ResolveLocationAsync(addressId, userId, district, city, addressLine, latitude, longitude);

        var customerDistrict = SriLankaDistricts.Normalize(destination.District)
            ?? SriLankaDistricts.Normalize(destination.City);

        // Fetch all active branches and their assignments for requested products
        var activeBranches = await db.Branches.AsNoTracking()
            .Where(b => b.IsActive && (b.AllowDelivery || b.AllowPickup))
            .OrderBy(b => b.Name)
            .ToListAsync();

        var branchProducts = await db.BranchProducts.AsNoTracking()
            .Where(bp => activeBranches.Select(b => b.Id).Contains(bp.BranchId) && productIds.Contains(bp.ProductId) && bp.IsAvailable)
            .ToListAsync();

        // 1. Delivery Evaluation
        var eligibleDeliveryBranches = new List<BranchFulfilmentDto>();
        if (store is { IsDeliveryEnabled: true })
        {
            foreach (var branch in activeBranches.Where(b => b.AllowDelivery))
            {
                // Check all products present and in sufficient available stock
                var branchLines = branchProducts.Where(bp => bp.BranchId == branch.Id && bp.AllowHomeDelivery).ToList();
                if (branchLines.Count < productIds.Length) continue;

                var stockSufficient = branchLines.All(bp => bp.AvailableStockQuantity >= quantities[bp.ProductId]);
                if (!stockSufficient) continue;

                var distanceResult = await routingService.CalculateDistanceAsync(branch, destination);
                var distanceKm = distanceResult.DistanceKm;

                // Evaluate all 4 service types
                var branchRules = await db.BranchDeliveryRules.AsNoTracking()
                    .Include(r => r.Zones)
                    .Where(r => r.BranchId == branch.Id && !r.IsDeleted)
                    .ToListAsync();

                var serviceDtos = new List<ServiceDeliveryOptionDto>();
                foreach (var serviceType in ServiceTypes)
                {
                    var dto = await EvaluateServiceOptionAsync(
                        branch, serviceType, branchRules.SingleOrDefault(r => r.ServiceType == serviceType),
                        products, branchLines, quantities, destination, distanceKm, targetDate, now, store);
                    serviceDtos.Add(dto);
                }

                eligibleDeliveryBranches.Add(new BranchFulfilmentDto
                {
                    BranchId = branch.Id,
                    Name = branch.Name,
                    Code = branch.Code,
                    City = branch.City,
                    District = branch.District ?? SriLankaDistricts.Normalize(branch.City),
                    IsSameDistrict = customerDistrict is not null && customerDistrict.Equals(
                        branch.District ?? SriLankaDistricts.Normalize(branch.City), StringComparison.OrdinalIgnoreCase),
                    Address = branch.Address,
                    DistanceKm = distanceKm,
                    IsRecommended = false,
                    Services = serviceDtos
                });
            }
        }

        // Sort delivery branches:
        // Branches with verified distance sorted by distance ascending, then by minimum fee, then by Id
        var sortedDelivery = eligibleDeliveryBranches
            .OrderBy(b => b.DistanceKm.HasValue ? 0 : 1)
            .ThenBy(b => b.DistanceKm ?? decimal.MaxValue)
            .ThenByDescending(b => b.IsSameDistrict)
            .ThenBy(b => b.Services.Where(s => s.IsEligible).Select(s => s.Fee).DefaultIfEmpty(decimal.MaxValue).Min())
            .ThenBy(b => b.BranchId)
            .ToList();

        // Mark recommended delivery branch
        int? recommendedDeliveryBranchId = null;
        BranchFulfilmentDto? recommendedBranchDto = null;
        if (sortedDelivery.Count > 0)
        {
            var best = sortedDelivery.FirstOrDefault(b => b.Services.Any(s => s.IsEligible)) ?? sortedDelivery[0];
            best.IsRecommended = true;
            recommendedDeliveryBranchId = best.BranchId;
            recommendedBranchDto = best;
        }

        // 2. Free Store Pickup Evaluation
        var pickupBranches = new List<BranchPickupDto>();
        if (store is { IsPickupEnabled: true })
        {
            foreach (var branch in activeBranches.Where(b => b.AllowPickup))
            {
                var branchLines = branchProducts.Where(bp => bp.BranchId == branch.Id && bp.AllowPickup).ToList();
                if (branchLines.Count < productIds.Length) continue;

                var stockSufficient = branchLines.All(bp => bp.AvailableStockQuantity >= quantities[bp.ProductId]);
                if (!stockSufficient) continue;

                var distanceResult = await routingService.CalculateDistanceAsync(branch, destination);
                var prepHours = branchLines.Max(bp => bp.PreparationHours);
                var earliestPickup = BranchInventory.PickupTime(null, prepHours);

                pickupBranches.Add(new BranchPickupDto
                {
                    BranchId = branch.Id,
                    Name = branch.Name,
                    Code = branch.Code,
                    City = branch.City,
                    District = branch.District ?? SriLankaDistricts.Normalize(branch.City),
                    IsSameDistrict = customerDistrict is not null && customerDistrict.Equals(
                        branch.District ?? SriLankaDistricts.Normalize(branch.City), StringComparison.OrdinalIgnoreCase),
                    Address = branch.Address,
                    DistanceKm = distanceResult.DistanceKm,
                    IsRecommended = false,
                    Fee = 0m,
                    PreparationHours = prepHours,
                    EarliestPickupAt = earliestPickup,
                    IsEligible = true,
                    Reason = null
                });
            }
        }

        var sortedPickup = pickupBranches
            .OrderBy(b => b.DistanceKm.HasValue ? 0 : 1)
            .ThenBy(b => b.DistanceKm ?? decimal.MaxValue)
            .ThenByDescending(b => b.IsSameDistrict)
            .ThenBy(b => b.BranchId)
            .ToList();

        int? recommendedPickupBranchId = null;
        if (sortedPickup.Count > 0)
        {
            sortedPickup[0].IsRecommended = true;
            recommendedPickupBranchId = sortedPickup[0].BranchId;
        }

        string? message = null;
        if (sortedDelivery.Count == 0 && sortedPickup.Count == 0)
        {
            message = "No eligible branch can fulfill all items in this order.";
        }

        return new FulfilmentOptionsResponse
        {
            CustomerDistrict = customerDistrict,
            RecommendedBranchId = recommendedDeliveryBranchId,
            RecommendedBranch = recommendedBranchDto,
            EligibleBranches = sortedDelivery,
            PickupBranches = sortedPickup,
            RecommendedPickupBranchId = recommendedPickupBranchId,
            Message = message
        };
    }

    private async Task<ServiceDeliveryOptionDto> EvaluateServiceOptionAsync(
        Branch branch,
        string serviceType,
        BranchDeliveryRule? rule,
        IReadOnlyList<Product> products,
        IReadOnlyList<BranchProduct> branchProducts,
        IReadOnlyDictionary<int, int> quantities,
        DeliveryLocation destination,
        decimal? distanceKm,
        DateOnly targetDate,
        DateTime now,
        StoreSetting store)
    {
        DeliveryOptionResponse categoryOption;
        // 1. Check Category Delivery Policies
        try
        {
            // Category check via existing deliveryOptionsService
            var catOptions = await deliveryOptionsService.GetProductOptionsAsync(products, targetDate,
                branchProducts.Max(b => b.PreparationHours), BranchPolicy(rule), NotBeforeDate(rule, serviceType, now));
            var catMatch = catOptions.Options.SingleOrDefault(o => o.Option.Equals(serviceType, StringComparison.OrdinalIgnoreCase));
            if (catMatch is null)
            {
                return new ServiceDeliveryOptionDto
                {
                    ServiceType = serviceType,
                    IsEligible = false,
                    Fee = 0m,
                    PricingMethod = rule?.PricingMethod ?? "Flat",
                    EarliestDeliveryAt = null,
                    AvailableSlots = [],
                    Reason = $"{serviceType} delivery is not supported for one or more products."
                };
            }
            categoryOption = catMatch;
        }
        catch (Exception)
        {
            // If CategoryDeliveryPolicy disallows or fails
            return new ServiceDeliveryOptionDto
            {
                ServiceType = serviceType,
                IsEligible = false,
                Fee = 0m,
                PricingMethod = rule?.PricingMethod ?? "Flat",
                Reason = $"{serviceType} delivery is not supported for these products."
            };
        }

        // 2. Check Branch Rule
        var isCompatibilityDefault = rule is null && (serviceType is "Standard" or "Scheduled");
        if (rule is null && !isCompatibilityDefault)
        {
            return new ServiceDeliveryOptionDto
            {
                ServiceType = serviceType,
                IsEligible = false,
                Fee = 0m,
                PricingMethod = "None",
                Reason = $"{serviceType} delivery is not configured at this branch."
            };
        }

        if (rule is not null && !rule.IsEnabled)
        {
            return new ServiceDeliveryOptionDto
            {
                ServiceType = serviceType,
                IsEligible = false,
                Fee = 0m,
                PricingMethod = rule.PricingMethod,
                Reason = $"{serviceType} delivery is disabled at this branch."
            };
        }

        // Maximum distance check
        var maxDistance = rule?.MaximumDistanceKm;
        if (maxDistance.HasValue && distanceKm.HasValue && distanceKm.Value > maxDistance.Value)
        {
            return new ServiceDeliveryOptionDto
            {
                ServiceType = serviceType,
                IsEligible = false,
                Fee = 0m,
                PricingMethod = rule?.PricingMethod ?? "Flat",
                Reason = $"Delivery distance ({distanceKm.Value} km) exceeds maximum delivery distance of {maxDistance.Value} km."
            };
        }

        // Same-Day specific rules
        if (serviceType == "SameDay")
        {
            if (rule?.MaxDailyOrders.HasValue == true)
            {
                var start = TimeZoneInfo.ConvertTimeToUtc(targetDate.ToDateTime(TimeOnly.MinValue), timeZone);
                var end = start.AddDays(1);
                var todayOrders = await db.Orders.CountAsync(o => o.BranchId == branch.Id
                    && o.DeliveryOption == "SameDay"
                    && o.Status != "Cancelled"
                    && o.RequestedDeliveryAt.HasValue
                    && o.RequestedDeliveryAt.Value >= start && o.RequestedDeliveryAt.Value < end);

                if (todayOrders >= rule.MaxDailyOrders.Value)
                {
                    categoryOption = categoryOption with { AvailableSlots = [] };
                }
            }
        }

        // Districts and legacy zones do not affect fixed or distance fees.
        decimal fee;
        string effectivePricingMethod;
        if (rule is not null && rule.PricingMethod == "Zone")
        {
            return new ServiceDeliveryOptionDto
            {
                ServiceType = serviceType,
                IsEligible = false,
                PricingMethod = "Zone",
                Reason = "Choose fixed or distance pricing for this branch service."
            };
        }
        else if (rule is not null && rule.PricingMethod == "Distance")
        {
            if (!distanceKm.HasValue)
            {
                return new ServiceDeliveryOptionDto
                {
                    ServiceType = serviceType,
                    IsEligible = false,
                    Fee = 0m,
                    PricingMethod = "Distance",
                    Reason = "Exact road distance could not be determined. Map pin or verified town required."
                };
            }
            fee = rule.BaseFee + (distanceKm.Value * rule.FeePerKm);
            effectivePricingMethod = "Distance";
        }
        else if (rule is not null && rule.PricingMethod == "Flat")
        {
            fee = rule.FlatFee;
            effectivePricingMethod = "Flat";
        }
        else
        {
            // Fallback compatibility default
            fee = store.BaseDeliveryFee;
            effectivePricingMethod = "Flat";
        }

        return new ServiceDeliveryOptionDto
        {
            ServiceType = serviceType,
            IsEligible = true,
            Fee = fee,
            PricingMethod = effectivePricingMethod,
            EarliestDeliveryAt = categoryOption.EarliestDeliveryAt,
            AvailableSlots = categoryOption.AvailableSlots.ToList(),
            DeliveryDateFrom = categoryOption.DeliveryDateFrom,
            DeliveryDateTo = categoryOption.DeliveryDateTo,
            MinimumDeliveryDays = categoryOption.MinimumDeliveryDays,
            MaximumDeliveryDays = categoryOption.MaximumDeliveryDays,
            Reason = null
        };
    }

    private static DeliveryPolicy BranchPolicy(BranchDeliveryRule? rule) => new() {
        SameDayEnabled = true, SurpriseEnabled = true,
        MinimumPreparationHours = rule?.MinimumPreparationHours ?? 0,
        AvailableDays = rule?.AvailableDays ?? 127,
        WindowStartMinute = rule?.WindowStartMinute ?? 540,
        WindowEndMinute = rule?.WindowEndMinute ?? 1080,
        SlotMinutes = rule?.SlotMinutes ?? 60
    };

    private DateOnly? NotBeforeDate(BranchDeliveryRule? rule, string serviceType, DateTime now) =>
        serviceType == "SameDay" && rule?.SameDayCutoffTime is TimeOnly cutoff
        && TimeOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, timeZone)) >= cutoff
            ? LocalDate(now).AddDays(1) : null;

    public async Task<DateTime?> ResolveCheckoutTimeAsync(Branch? branch, IReadOnlyCollection<Product> products,
        string? option, DateTime? requestedAt, bool exactTime)
    {
        if (branch is null) return requestedAt;
        option ??= requestedAt.HasValue ? "Scheduled" : "Standard";
        var rule = await db.BranchDeliveryRules.AsNoTracking().SingleOrDefaultAsync(r => r.BranchId == branch.Id && r.ServiceType == option && !r.IsDeleted);
        var ids = products.Select(p => p.Id).ToArray();
        var prep = await db.BranchProducts.Where(p => p.BranchId == branch.Id && ids.Contains(p.ProductId))
            .Select(p => p.PreparationHours).DefaultIfEmpty().MaxAsync();
        var date = requestedAt.HasValue ? LocalDate(requestedAt.Value.ToUniversalTime()) : (DateOnly?)null;
        var choices = await deliveryOptionsService.GetProductOptionsAsync(products, date, prep, BranchPolicy(rule),
            NotBeforeDate(rule, option, clock.GetUtcNow().UtcDateTime));
        var choice = choices.Options.SingleOrDefault(c => c.Option == option)
            ?? throw ApiException.Conflict("No delivery date satisfies the configured conditions.");
        if (exactTime) {
            if (!requestedAt.HasValue || !choice.AvailableSlots.Contains(requestedAt.Value.ToUniversalTime()))
                throw ApiException.Invalid("Choose an available delivery date and time. Refresh delivery options.");
            return requestedAt.Value.ToUniversalTime();
        }
        return choice.EarliestDeliveryAt;
    }

    public async Task<(decimal Fee, decimal? VerifiedDistanceKm, int? RuleId)> CalculateCheckoutDeliveryFeeAsync(
        Branch? branch,
        string? deliveryOption,
        DateTime? requestedAt,
        Address deliveryAddress,
        IReadOnlyCollection<Product> products)
    {
        deliveryOption ??= requestedAt.HasValue ? "Scheduled" : "Standard";
        if (branch is null)
        {
            var store = await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1);
            return (store?.BaseDeliveryFee ?? 0m, null, null);
        }

        if (!branch.IsActive || !branch.AllowDelivery)
            throw ApiException.Conflict($"Home delivery is disabled at branch '{branch.Name}'.");

        var location = await routingService.ResolveLocationAsync(
            deliveryAddress.Id == 0 ? null : deliveryAddress.Id,
            deliveryAddress.UserId == 0 ? null : deliveryAddress.UserId,
            deliveryAddress.District, deliveryAddress.City, deliveryAddress.AddressLine1,
            deliveryAddress.Latitude, deliveryAddress.Longitude);

        var distanceResult = await routingService.CalculateDistanceAsync(branch, location);
        var distanceKm = distanceResult.DistanceKm;

        var rule = await db.BranchDeliveryRules.AsNoTracking()
            .Include(r => r.Zones)
            .SingleOrDefaultAsync(r => r.BranchId == branch.Id && r.ServiceType == deliveryOption && !r.IsDeleted);

        if (rule is null)
        {
            if (deliveryOption is "Standard" or "Scheduled")
            {
                var store = await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1);
                return (store?.BaseDeliveryFee ?? 0m, distanceKm, null);
            }
            throw ApiException.Conflict($"{deliveryOption} delivery is not configured for branch '{branch.Name}'.");
        }

        if (!rule.IsEnabled)
            throw ApiException.Conflict($"{deliveryOption} delivery is disabled at branch '{branch.Name}'.");

        if (rule.MaximumDistanceKm.HasValue && distanceKm.HasValue && distanceKm.Value > rule.MaximumDistanceKm.Value)
            throw ApiException.Conflict($"Delivery destination ({distanceKm.Value} km) exceeds the maximum permitted distance of {rule.MaximumDistanceKm.Value} km for branch '{branch.Name}'.");

        var now = clock.GetUtcNow().UtcDateTime;
        var today = LocalDate(now);

        if (deliveryOption == "SameDay")
        {
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(now, timeZone);
            var currentLocalTime = TimeOnly.FromDateTime(localNow);

            if ((!requestedAt.HasValue || LocalDate(requestedAt.Value.ToUniversalTime()) == today)
                && rule.SameDayCutoffTime.HasValue && currentLocalTime >= rule.SameDayCutoffTime.Value)
                throw ApiException.Conflict("Cutoff time for same-day delivery has passed.");

            if (rule.MaxDailyOrders.HasValue)
            {
                var capacityDate = requestedAt.HasValue ? LocalDate(requestedAt.Value.ToUniversalTime()) : today;
                var start = TimeZoneInfo.ConvertTimeToUtc(capacityDate.ToDateTime(TimeOnly.MinValue), timeZone);
                var end = start.AddDays(1);
                var count = await db.Orders.CountAsync(o => o.BranchId == branch.Id
                    && o.DeliveryOption == "SameDay"
                    && o.Status != "Cancelled"
                    && o.RequestedDeliveryAt.HasValue
                    && o.RequestedDeliveryAt.Value >= start && o.RequestedDeliveryAt.Value < end);

                if (count >= rule.MaxDailyOrders.Value)
                    throw ApiException.Conflict("Daily delivery capacity has been reached for this branch.");
            }
        }

        decimal fee;
        if (rule.PricingMethod == "Distance")
        {
            if (!distanceKm.HasValue)
                throw ApiException.Conflict("Verified road distance could not be determined for distance-based delivery fee.");
            fee = rule.BaseFee + (distanceKm.Value * rule.FeePerKm);
        }
        else if (rule.PricingMethod == "Flat")
        {
            fee = rule.FlatFee;
        }
        else if (rule.PricingMethod == "Zone")
        {
            throw ApiException.Conflict("Choose fixed or distance pricing for this branch service.");
        }
        else
        {
            fee = rule.FlatFee;
        }

        return (fee, distanceKm, rule.Id);
    }

    private DateOnly LocalDate(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone));

    private async Task EnsureBranchExistsAsync(int branchId)
    {
        if (!await db.Branches.AnyAsync(b => b.Id == branchId))
            throw ApiException.Missing("Branch not found.");
    }

    private static void ValidateRequest(object request)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, true))
            throw ApiException.Invalid(string.Join(" ", errors.Select(e => e.ErrorMessage)));
    }

    private static BranchDeliveryRuleResponse MapRuleResponse(BranchDeliveryRule r) => new(
        r.Id,
        r.BranchId,
        r.ServiceType,
        r.IsEnabled,
        r.PricingMethod,
        r.FlatFee,
        r.BaseFee,
        r.FeePerKm,
        r.MaximumDistanceKm,
        r.MinimumPreparationHours,
        r.AvailableDays,
        r.WindowStartMinute,
        r.WindowEndMinute,
        r.SlotMinutes,
        r.SameDayCutoffTime,
        r.MaxDailyOrders,
        r.IsDeleted,
        r.CreatedAt,
        r.Zones.Select(z => new BranchDeliveryZoneResponse(z.Id, z.BranchDeliveryRuleId, z.District, z.Town, z.Fee, z.MaximumDistanceKm, z.IsActive)).ToList()
    );
}
