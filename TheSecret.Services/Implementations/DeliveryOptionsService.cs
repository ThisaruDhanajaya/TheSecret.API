using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheSecret.Models.Configuration;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class DeliveryOptionsService(ApplicationDbContext db, TimeProvider clock,
    IOptions<DeliverySchedulingSettings> settings) : IDeliveryOptionsService
{
    private static readonly string[] Options = ["Standard", "SameDay", "Scheduled", "Surprise"];
    private readonly TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(settings.Value.TimeZoneId);
    // Unconfigured classifications retain the previous continuous scheduling behavior.
    private static DeliveryPolicy LegacyPolicy => new() { SlotMinutes = 0 };
    private static DeliveryPolicy CategoryDefault(string? name)
    {
        var category = name?.Trim().ToLowerInvariant();
        if (category is not ("cakes" or "flowers" or "chocolates" or "personalized gifts" or "gift boxes"))
            return LegacyPolicy;
        return new DeliveryPolicy { SlotMinutes = 0, StandardEnabled = true, ScheduledEnabled = true,
            SurpriseEnabled = true, SameDayEnabled = category is "cakes" or "flowers" or "gift boxes" };
    }

    public async Task<DeliveryOptionsResponse> GetOptionsAsync(int userId, int? productId, DateOnly? date, int? branchId = null)
    {
        var ids = productId.HasValue ? new[] { productId.Value } : await db.CartItems.AsNoTracking()
            .Where(i => i.Cart.UserId == userId).Select(i => i.ProductId).ToArrayAsync();
        if (ids.Length == 0) throw ApiException.Invalid("Your cart is empty.");
        var products = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync();
        if (products.Count != ids.Distinct().Count()) throw ApiException.Missing("Product not found.");
        if (products.Any(p => p.StockQuantity < 1 || p.Price <= 0))
            throw ApiException.Conflict("A product is unavailable for delivery.");
        var now = clock.GetUtcNow().UtcDateTime;
        var today = LocalDate(now);
        var day = date ?? today;
        if (day < today || day > today.AddDays(180)) throw ApiException.Invalid("Choose a date within the next 180 days.");
        var store = await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1);
        if (store is { IsStoreOpen: false } || store is { IsDeliveryEnabled: false })
            return new(zone.Id, day, [], "Delivery is currently unavailable.");
        var policies = await ResolveAsync(products);
        if (!branchId.HasValue && products.Any(p => p.BranchInventoryEnabled))
            return new(zone.Id, day, [], "Select one branch that can fulfill every cart product.");
        if (branchId.HasValue)
        {
            await BranchInventory.SelectBranchAsync(db, branchId, pickup: false);
            var rows = await db.BranchProducts.AsNoTracking().Where(b => b.BranchId == branchId && ids.Contains(b.ProductId)).ToListAsync();
            var quantities = productId.HasValue ? new Dictionary<int, int> { [productId.Value] = 1 }
                : await db.CartItems.Where(i => i.Cart.UserId == userId).GroupBy(i => i.ProductId)
                    .Select(g => new { ProductId = g.Key, Quantity = g.Sum(i => i.Quantity) }).ToDictionaryAsync(i => i.ProductId, i => i.Quantity);
            if (products.Any(p => !rows.Any(b => b.ProductId == p.Id && b.IsAvailable && b.AllowHomeDelivery && b.AvailableStockQuantity >= quantities[p.Id])))
                return new(zone.Id, day, [], "The selected branch cannot deliver every cart product with the requested quantity.");
            policies.Add(PreparationPolicy(rows.Max(b => b.PreparationHours)));
        }
        return BuildOptions(policies, day, now);
    }

    public async Task<DeliveryOptionsResponse> GetProductOptionsAsync(IReadOnlyCollection<Product> products, DateOnly? date, int minimumPreparationHours = 0,
        DeliveryPolicy? branchPolicy = null, DateOnly? notBeforeDate = null)
    {
        if (products.Count == 0) throw ApiException.Invalid("Choose products for delivery.");
        var now = clock.GetUtcNow().UtcDateTime;
        var day = date ?? LocalDate(now);
        if (day < LocalDate(now) || day > LocalDate(now).AddDays(180)) throw ApiException.Invalid("Choose a date within the next 180 days.");
        var policies = await ResolveAsync(products);
        if (minimumPreparationHours > 0) policies.Add(PreparationPolicy(minimumPreparationHours));
        if (branchPolicy is not null) policies.Add(branchPolicy);
        return BuildOptions(policies, day, now, notBeforeDate);
    }

    private DeliveryOptionsResponse BuildOptions(IReadOnlyList<DeliveryPolicy> policies, DateOnly day, DateTime now, DateOnly? notBeforeDate = null)
    {
        var result = new List<DeliveryOptionResponse>();
        foreach (var option in Options)
        {
            if (!policies.All(p => Enabled(p, option))) continue;
            var earliest = FirstSlot(policies, option, now, notBeforeDate);
            if (earliest is null) continue;
            var ranges = policies.Where(p => p.StandardMinDeliveryDays.HasValue).ToList();
            var minDays = ranges.Count > 0 ? ranges.Max(p => p.StandardMinDeliveryDays!.Value) : (int?)null;
            var maxDays = ranges.Count > 0 ? ranges.Min(p => p.StandardMaxDeliveryDays!.Value) : (int?)null;
            DateOnly? latest = null;
            if (option == "Standard" && maxDays.HasValue) {
                for (var days = maxDays.Value; days >= minDays!.Value; days--) {
                    var candidate = LocalDate(now).AddDays(days);
                    if (Slots(policies, option, candidate, now).Count > 0) { latest = candidate; break; }
                }
            }
            result.Add(new(option, earliest.Value, notBeforeDate.HasValue && day < notBeforeDate.Value ? [] : Slots(policies, option, day, now),
                option == "Standard" ? LocalDate(earliest.Value) : null, latest,
                option == "Standard" ? minDays : null, option == "Standard" ? maxDays : null));
        }
        return new(zone.Id, day, result, result.Count == 0
            ? "No common delivery option or time is available for every product. Order these products separately or contact the store."
            : null);
    }

    public async Task<DateTime?> ValidateAsync(IReadOnlyCollection<Product> products, string? option, DateTime? requestedAt, int minimumPreparationHours = 0)
    {
        option ??= requestedAt.HasValue ? "Scheduled" : "Standard";
        if (!Options.Contains(option)) throw ApiException.Invalid("Unknown delivery option.");
        if (products.Count == 0) throw ApiException.Invalid("Choose products for delivery.");
        var store = await db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1);
        if (store is { IsStoreOpen: false } || store is { IsDeliveryEnabled: false })
            throw ApiException.Conflict("Delivery is currently unavailable.");
        var policies = await ResolveAsync(products);
        if (minimumPreparationHours > 0) policies.Add(PreparationPolicy(minimumPreparationHours));
        if (!policies.All(p => Enabled(p, option)))
            throw ApiException.Conflict($"{option} delivery is unavailable for one or more products. Refresh delivery options or order separately.");
        var now = clock.GetUtcNow().UtcDateTime;
        if (requestedAt.HasValue)
        {
            if (requestedAt.Value.Kind == DateTimeKind.Unspecified)
                throw ApiException.Invalid("Delivery time must include a UTC Z or timezone offset.");
            var utc = requestedAt.Value.ToUniversalTime();
            if (!Valid(policies, option, utc, now))
                throw ApiException.Invalid("Delivery time is outside the common available slots, preparation time, or Same-Day date. Refresh delivery options.");
            return utc;
        }
        if (option is "Scheduled" or "Surprise") throw ApiException.Invalid("Choose a delivery date and time slot.");
        var earliest = FirstSlot(policies, option, now)
            ?? throw ApiException.Conflict("No common delivery time is available for every product. Order separately or contact the store.");
        return option == "Standard" && policies.All(p => p.SlotMinutes == 0 && p.MinimumPreparationHours == 0 && !p.StandardMinDeliveryDays.HasValue) ? null : earliest;
    }

    private static DeliveryPolicy PreparationPolicy(int hours) => new() {
        MinimumPreparationHours = hours, SlotMinutes = 0, SameDayEnabled = true, SurpriseEnabled = true
    };

    private async Task<List<DeliveryPolicy>> ResolveAsync(IReadOnlyCollection<Product> products)
    {
        var categoryIds = products.Select(p => p.CategoryId).ToArray();
        var subIds = products.Select(p => p.SubCategoryId).ToArray();
        var typeIds = products.Select(p => p.ProductTypeId).ToArray();
        var categories = await db.Categories.AsNoTracking().Where(c => categoryIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id);
        var subs = await db.SubCategories.AsNoTracking().Where(s => subIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id);
        var types = await db.ProductTypes.AsNoTracking().Where(t => typeIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id);
        var policies = await db.DeliveryPolicies.AsNoTracking().Where(p => categoryIds.Contains(p.CategoryId)
            || subIds.Contains(p.SubCategoryId) || typeIds.Contains(p.ProductTypeId)).ToListAsync();
        var result = new List<DeliveryPolicy>();
        foreach (var product in products)
        {
            if (!product.IsActive
                || (product.IsPerishable && product.ExpiresAt <= clock.GetUtcNow().UtcDateTime))
                throw ApiException.Conflict("A product is unavailable for delivery.");
            if (product.CategoryId is int c && (!categories.TryGetValue(c, out var category) || !category.IsActive)
                || product.SubCategoryId is int s && (!subs.TryGetValue(s, out var sub) || !sub.IsActive || sub.CategoryId != product.CategoryId)
                || product.ProductTypeId is int t && (!types.TryGetValue(t, out var type) || !type.IsActive || type.SubCategoryId != product.SubCategoryId))
                throw ApiException.Conflict("A product has an inactive or inconsistent classification.");
            result.Add(policies.SingleOrDefault(p => p.ProductTypeId.HasValue && p.ProductTypeId == product.ProductTypeId)
                ?? policies.SingleOrDefault(p => p.SubCategoryId.HasValue && p.SubCategoryId == product.SubCategoryId)
                ?? policies.SingleOrDefault(p => p.CategoryId.HasValue && p.CategoryId == product.CategoryId)
                ?? CategoryDefault(product.CategoryId is int categoryId && categories.TryGetValue(categoryId, out var parent) ? parent.Name : null));
        }
        return result;
    }

    private static bool Enabled(DeliveryPolicy p, string option) => p.IsDeliveryAvailable && option switch
    {
        "Standard" => p.StandardEnabled, "SameDay" => p.SameDayEnabled,
        "Scheduled" => p.ScheduledEnabled, "Surprise" => p.SurpriseEnabled, _ => false
    };

    private DateOnly LocalDate(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, zone));

    private bool Valid(IReadOnlyList<DeliveryPolicy> policies, string option, DateTime utc, DateTime now)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
        var day = DateOnly.FromDateTime(local);
        if (utc <= now || day > LocalDate(now).AddDays(180)) return false;
        var deliveryDays = day.DayNumber - LocalDate(now).DayNumber;
        if (option == "Standard" && policies.Any(p =>
            deliveryDays < (p.StandardMinDeliveryDays ?? 0) || deliveryDays > (p.StandardMaxDeliveryDays ?? 180))) return false;
        var minute = local.Hour * 60 + local.Minute;
        return policies.All(p => utc >= now.AddHours(p.MinimumPreparationHours)
            && (p.AvailableDays & (1 << (int)local.DayOfWeek)) != 0
            && minute >= p.WindowStartMinute && minute < p.WindowEndMinute
            && (p.SlotMinutes == 0 || (minute + p.SlotMinutes <= p.WindowEndMinute
                && (minute - p.WindowStartMinute) % p.SlotMinutes == 0 && local.Second == 0 && local.Ticks % TimeSpan.TicksPerSecond == 0)));
    }

    private List<DateTime> Slots(IReadOnlyList<DeliveryPolicy> policies, string option, DateOnly day, DateTime now)
    {
        var slots = new List<DateTime>();
        if (policies.Any(p => (p.AvailableDays & (1 << (int)day.DayOfWeek)) == 0)) return slots;
        for (var minute = policies.Max(p => p.WindowStartMinute); minute < policies.Min(p => p.WindowEndMinute); minute++)
        {
            var local = day.ToDateTime(TimeOnly.MinValue).AddMinutes(minute);
            if (zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local)) continue;
            var utc = TimeZoneInfo.ConvertTimeToUtc(local, zone);
            // Continuous legacy windows offer hourly suggestions; validation still accepts any future instant.
            if (policies.All(p => p.SlotMinutes == 0) && minute % 60 != 0) continue;
            if (Valid(policies, option, utc, now)) slots.Add(utc);
        }
        return slots;
    }

    private DateTime? FirstSlot(IReadOnlyList<DeliveryPolicy> policies, string option, DateTime now, DateOnly? notBeforeDate = null)
    {
        var today = LocalDate(now);
        for (var d = Math.Max(0, (notBeforeDate ?? today).DayNumber - today.DayNumber); d <= 180; d++)
        {
            var slots = Slots(policies, option, today.AddDays(d), now);
            if (slots.Count > 0) return slots[0];
        }
        return null;
    }

    public async Task<DeliveryPolicyResponse> GetPolicyAsync(string scope, int id)
    {
        var (categoryId, subId, typeId) = await TargetAsync(scope, id);
        var policies = await db.DeliveryPolicies.AsNoTracking().Where(p => p.CategoryId == categoryId && p.CategoryId != null
            || p.SubCategoryId == subId && p.SubCategoryId != null || p.ProductTypeId == typeId && p.ProductTypeId != null).ToListAsync();
        var policy = policies.SingleOrDefault(p => typeId.HasValue && p.ProductTypeId == typeId)
            ?? policies.SingleOrDefault(p => subId.HasValue && p.SubCategoryId == subId)
            ?? policies.SingleOrDefault(p => p.CategoryId == categoryId)
            ?? CategoryDefault(await db.Categories.Where(c => c.Id == categoryId).Select(c => c.Name).SingleAsync());
        var source = policy.ProductTypeId.HasValue ? "product-types" : policy.SubCategoryId.HasValue ? "subcategories"
            : policy.CategoryId.HasValue ? "categories" : "default";
        return new(scope, id, source, source == scope, policy);
    }

    public async Task<DeliveryPolicyResponse> SavePolicyAsync(string scope, int id, DeliveryPolicyRequest request)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, true))
            throw ApiException.Invalid(string.Join(" ", errors.Select(e => e.ErrorMessage)));
        await TargetAsync(scope, id);
        var policy = await OwnPolicyAsync(scope, id);
        if (policy is null)
        {
            policy = new DeliveryPolicy {
                CategoryId = scope == "categories" ? id : null,
                SubCategoryId = scope == "subcategories" ? id : null,
                ProductTypeId = scope == "product-types" ? id : null
            };
            db.DeliveryPolicies.Add(policy);
        }
        db.Entry(policy).CurrentValues.SetValues(request);
        await db.SaveChangesAsync();
        return await GetPolicyAsync(scope, id);
    }

    public async Task DeletePolicyAsync(string scope, int id)
    {
        await TargetAsync(scope, id);
        var policy = await OwnPolicyAsync(scope, id);
        if (policy is not null) { db.DeliveryPolicies.Remove(policy); await db.SaveChangesAsync(); }
    }

    private Task<DeliveryPolicy?> OwnPolicyAsync(string scope, int id) => db.DeliveryPolicies.SingleOrDefaultAsync(p =>
        scope == "categories" && p.CategoryId == id || scope == "subcategories" && p.SubCategoryId == id
        || scope == "product-types" && p.ProductTypeId == id);

    private async Task<(int Category, int? Sub, int? Type)> TargetAsync(string scope, int id)
    {
        if (scope == "categories" && await db.Categories.AnyAsync(c => c.Id == id)) return (id, null, null);
        if (scope == "subcategories")
        {
            var sub = await db.SubCategories.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id);
            if (sub is not null) return (sub.CategoryId, id, null);
        }
        if (scope == "product-types")
        {
            var type = await db.ProductTypes.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id);
            if (type is not null)
            {
                var sub = await db.SubCategories.AsNoTracking().SingleAsync(s => s.Id == type.SubCategoryId);
                return (sub.CategoryId, sub.Id, id);
            }
        }
        throw ApiException.Missing("Classification or delivery settings scope not found.");
    }
}
