
using Microsoft.EntityFrameworkCore;
using TheSecret.Models.DTOs.Vendors;
using TheSecret.Models.Entities;
using TheSecret.Data.Context;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class VendorService : IVendorService
{
    private readonly ApplicationDbContext _db;

    public VendorService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<List<VendorResponse>> GetAllAsync()
    {
        return await _db.Set<Vendor>()
            .AsNoTracking()
            .OrderByDescending(v => v.Id)
            .Select(v => new VendorResponse
            {
                Id = v.Id,
                BusinessName = v.BusinessName,
                ContactPerson = v.ContactPerson,
                Email = v.Email,
                Phone = v.Phone,
                District = v.District,
                VendorType = v.VendorType,
                IsActive = v.IsActive, Address = v.Address, Description = v.Description, LogoUrl = v.LogoUrl,
                BannerUrl = v.BannerUrl, WebsiteUrl = v.WebsiteUrl, CreatedAt = v.CreatedAt,
                ProductCount = _db.Products.Count(p => p.SellerVendorId == v.Id)
            })
            .ToListAsync();
    }

    public async Task<VendorResponse?> GetByIdAsync(int id)
    {
        return await _db.Set<Vendor>()
            .AsNoTracking()
            .Where(v => v.Id == id)
            .Select(v => new VendorResponse
            {
                Id = v.Id,
                BusinessName = v.BusinessName,
                ContactPerson = v.ContactPerson,
                Email = v.Email,
                Phone = v.Phone,
                District = v.District,
                VendorType = v.VendorType,
                IsActive = v.IsActive, Address = v.Address, Description = v.Description, LogoUrl = v.LogoUrl,
                BannerUrl = v.BannerUrl, WebsiteUrl = v.WebsiteUrl, CreatedAt = v.CreatedAt,
                ProductCount = _db.Products.Count(p => p.SellerVendorId == v.Id)
            })
            .FirstOrDefaultAsync();
    }

    public async Task<VendorResponse> CreateAsync(
        CreateVendorRequest request)
    {
        var vendor = new Vendor
        {
            BusinessName = request.BusinessName,
            ContactPerson = request.ContactPerson,
            Email = request.Email,
            Phone = request.Phone,
            Address = request.Address,
            District = request.District,
            VendorType = request.VendorType.Trim(), Description = request.Description?.Trim(), LogoUrl = request.LogoUrl?.Trim(),
            BannerUrl = request.BannerUrl?.Trim(), WebsiteUrl = request.WebsiteUrl?.Trim()
        };

        _db.Set<Vendor>().Add(vendor);
        await _db.SaveChangesAsync();

        return (await GetByIdAsync(vendor.Id))!;
    }

    public async Task<bool> UpdateAsync(
        int id, UpdateVendorRequest request)
    {
        var vendor = await _db.Set<Vendor>().FindAsync(id);

        if (vendor == null) return false;

        vendor.BusinessName = request.BusinessName;
        vendor.ContactPerson = request.ContactPerson;
        vendor.Email = request.Email;
        vendor.Phone = request.Phone;
        vendor.Address = request.Address;
        vendor.District = request.District;
        vendor.VendorType = request.VendorType;
        vendor.IsActive = request.IsActive;
        vendor.Description = request.Description?.Trim(); vendor.LogoUrl = request.LogoUrl?.Trim();
        vendor.BannerUrl = request.BannerUrl?.Trim(); vendor.WebsiteUrl = request.WebsiteUrl?.Trim();

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeactivateAsync(int id)
    {
        var vendor = await _db.Set<Vendor>().FindAsync(id);

        if (vendor == null) return false;

        vendor.IsActive = false;

        await _db.SaveChangesAsync();
        return true;
    }

    private async Task RequireVendorAsync(int id)
    {
        if (!await _db.Vendors.AnyAsync(v => v.Id == id && v.IsActive)) throw TheSecret.Utility.Responses.ApiException.Missing("Active vendor not found.");
    }
    public async Task<object> GetAssignmentsAsync(int id)
    {
        if (!await _db.Vendors.AnyAsync(v => v.Id == id)) throw TheSecret.Utility.Responses.ApiException.Missing("Vendor not found.");
        var products = await _db.VendorProducts.AsNoTracking().Where(v => v.VendorId == id)
            .Select(v => new { v.ProductId, v.PurchasePrice, v.IsAvailable, v.LeadTimeDays }).ToListAsync();
        var branches = await _db.VendorBranches.AsNoTracking().Where(v => v.VendorId == id)
            .Select(v => new { v.BranchId, v.IsActive }).ToListAsync();
        return new { Products = products, Branches = branches };
    }
    public async Task AssignProductAsync(int id, AssignVendorProductRequest request)
    {
        await RequireVendorAsync(id);
        if (request.PurchasePrice < 0 || request.LeadTimeDays < 0) throw TheSecret.Utility.Responses.ApiException.Invalid("Price and lead time cannot be negative.");
        if (!await _db.Products.AnyAsync(p => p.Id == request.ProductId)) throw TheSecret.Utility.Responses.ApiException.Invalid("Product not found.");
        var link = await _db.VendorProducts.SingleOrDefaultAsync(v => v.VendorId == id && v.ProductId == request.ProductId);
        if (link is null) { link = new VendorProduct { VendorId = id, ProductId = request.ProductId }; _db.VendorProducts.Add(link); }
        link.PurchasePrice = request.PurchasePrice; link.LeadTimeDays = request.LeadTimeDays; link.IsAvailable = true;
        await _db.SaveChangesAsync();
    }
    public async Task RemoveProductAsync(int id, int productId)
    {
        var link = await _db.VendorProducts.SingleOrDefaultAsync(v => v.VendorId == id && v.ProductId == productId);
        if (link is null) throw TheSecret.Utility.Responses.ApiException.Missing("Assignment not found.");
        link.IsAvailable = false; await _db.SaveChangesAsync();
    }
    public async Task AssignBranchAsync(int id, int branchId)
    {
        await RequireVendorAsync(id);
        if (!await _db.Branches.AnyAsync(b => b.Id == branchId)) throw TheSecret.Utility.Responses.ApiException.Invalid("Branch not found.");
        var link = await _db.VendorBranches.SingleOrDefaultAsync(v => v.VendorId == id && v.BranchId == branchId);
        if (link is null) { link = new VendorBranch { VendorId = id, BranchId = branchId }; _db.VendorBranches.Add(link); }
        link.IsActive = true; await _db.SaveChangesAsync();
    }
    public async Task RemoveBranchAsync(int id, int branchId)
    {
        var link = await _db.VendorBranches.SingleOrDefaultAsync(v => v.VendorId == id && v.BranchId == branchId);
        if (link is null) throw TheSecret.Utility.Responses.ApiException.Missing("Assignment not found.");
        link.IsActive = false; await _db.SaveChangesAsync();
    }

    public async Task SetUserAccessAsync(int id, int userId, bool active)
    {
        await RequireVendorAsync(id);
        if (!await _db.Users.AnyAsync(u => u.Id == userId && u.Role == "Vendor" && u.IsActive)) throw ApiException.Invalid("Active vendor user not found.");
        var link = await _db.VendorUserAccesses.SingleOrDefaultAsync(a => a.VendorId == id && a.UserId == userId);
        if (link is null) { link = new VendorUserAccess { VendorId = id, UserId = userId }; _db.VendorUserAccesses.Add(link); }
        link.IsActive = active; await _db.SaveChangesAsync();
    }
}
