
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.API.DTOs.Returns;
using TheSecret.API.Models.Returns;

namespace TheSecret.API.Services.Returns;

public class ReturnPolicyService
{
    private readonly ApplicationDbContext _db;
    private readonly IReturnOrderGateway _gateway;

    public ReturnPolicyService(
        ApplicationDbContext db,
        IReturnOrderGateway gateway)
    {
        _db = db;
        _gateway = gateway;
    }

    public async Task<List<ReturnPolicy>> GetAllAsync()
    {
        return await _db.ReturnPolicies
            .AsNoTracking()
            .OrderBy(x => x.Scope)
            .ThenBy(x => x.TargetId)
            .ToListAsync();
    }

    public async Task<ReturnPolicy?> GetByIdAsync(int id)
    {
        return await _db.ReturnPolicies
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);
    }

    public async Task<ReturnPolicy> SaveAsync(
        SaveReturnPolicyDto dto)
    {
        if (dto.ReturnDays is < 0 or > 365) throw new ArgumentException("Return days must be between 0 and 365.");
        if (!Enum.IsDefined(dto.Scope))
            throw new ArgumentException("Invalid scope.");

        if (dto.Scope == ReturnPolicyScope.Store &&
            dto.TargetId != 0)
            throw new ArgumentException(
                "Store TargetId must be 0.");

        if (dto.Scope != ReturnPolicyScope.Store &&
            dto.TargetId <= 0)
            throw new ArgumentException(
                "Invalid target ID.");

        bool exists = dto.Scope switch
        {
            ReturnPolicyScope.Store => true,

            ReturnPolicyScope.Category =>
                await _gateway.CategoryExistsAsync(dto.TargetId),

            ReturnPolicyScope.Subcategory =>
                await _gateway.SubcategoryExistsAsync(dto.TargetId),

            ReturnPolicyScope.Product =>
                await _gateway.ProductExistsAsync(dto.TargetId),

            _ => false
        };

        if (!exists)
            throw new KeyNotFoundException(
                "Category, subcategory or product not found.");

        var policy = await _db.ReturnPolicies
            .FirstOrDefaultAsync(x =>
                x.Scope == dto.Scope &&
                x.TargetId == dto.TargetId);

        if (policy == null)
        {
            policy = new ReturnPolicy
            {
                Scope = dto.Scope,
                TargetId = dto.TargetId
            };

            _db.ReturnPolicies.Add(policy);
        }

        policy.IsReturnable = dto.IsReturnable;
        policy.ReturnDays = dto.ReturnDays;

        policy.AllowDamaged = dto.AllowDamaged;
        policy.AllowWrongItem = dto.AllowWrongItem;
        policy.AllowDefective = dto.AllowDefective;
        policy.AllowChangeOfMind = dto.AllowChangeOfMind;

        policy.RequiresImages = dto.RequiresImages;
        policy.RequiresPickup = dto.RequiresPickup;
        policy.AllowReplacement = dto.AllowReplacement;
        policy.AllowPartialRefund = dto.AllowPartialRefund;

        policy.PolicyDescription = dto.PolicyDescription;
        policy.IsActive = dto.IsActive;
        policy.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return policy;
    }

    public async Task<ReturnPolicy> ResolveAsync(
        int productId,
        int? subcategoryId,
        int categoryId)
    {
        var policies = await _db.ReturnPolicies
            .AsNoTracking()
            .Where(x => x.IsActive)
            .ToListAsync();

        var productPolicy = policies.FirstOrDefault(x =>
            x.Scope == ReturnPolicyScope.Product &&
            x.TargetId == productId);

        if (productPolicy != null)
            return productPolicy;

        if (subcategoryId.HasValue)
        {
            var subPolicy = policies.FirstOrDefault(x =>
                x.Scope == ReturnPolicyScope.Subcategory &&
                x.TargetId == subcategoryId.Value);

            if (subPolicy != null)
                return subPolicy;
        }

        var categoryPolicy = policies.FirstOrDefault(x =>
            x.Scope == ReturnPolicyScope.Category &&
            x.TargetId == categoryId);

        if (categoryPolicy != null)
            return categoryPolicy;

        return policies.FirstOrDefault(x =>
            x.Scope == ReturnPolicyScope.Store &&
            x.TargetId == 0)
            ?? new ReturnPolicy
            {
                Scope = ReturnPolicyScope.Store,
                TargetId = 0,
                IsReturnable = true,
                ReturnDays = 14,
                PolicyDescription = "Request a return within 14 days of delivery. Include photos and keep the product and its packaging for inspection."
            };
    }

    public async Task DeleteAsync(int id)
    {
        var policy = await _db.ReturnPolicies.FindAsync(id);

        if (policy == null)
            throw new KeyNotFoundException(
                "Return policy not found.");

        _db.ReturnPolicies.Remove(policy);
        await _db.SaveChangesAsync();
    }
}


