using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Addresses;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class AddressService(ApplicationDbContext db) : IAddressService
{
    public async Task<IReadOnlyList<Address>> GetAllAsync(int userId) =>
        await db.Set<Address>().AsNoTracking().Where(address => address.UserId == userId)
            // Checkout creates immutable recipient snapshots; keep those out of the address book.
            .Where(address => !db.Orders.Any(order => order.AddressId == address.Id
                && order.CustomerNote != null && order.CustomerNote.StartsWith("Checkout reference: ")))
            .OrderBy(address => address.Id).ToListAsync();

    public Task<Address?> GetByIdAsync(int id, int userId) =>
        db.Set<Address>().AsNoTracking().SingleOrDefaultAsync(address => address.Id == id && address.UserId == userId);

    public async Task<Address> CreateAsync(int userId, AddressRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await CommerceLocks.UserAsync(db, userId);
        if (request.IsDefault) await ClearDefaults(userId);
        var address = new Address { UserId = userId };
        Apply(address, request);
        db.Add(address);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return address;
    }

    public async Task<bool> UpdateAsync(int id, int userId, AddressRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await CommerceLocks.UserAsync(db, userId);
        var address = await db.Set<Address>().SingleOrDefaultAsync(address => address.Id == id && address.UserId == userId);
        if (address is null) return false;
        // Preserve the address used to calculate an existing order's delivery.
        if (await db.Orders.AnyAsync(order => order.AddressId == id))
            throw ApiException.Conflict("This address is used by an order. Create a new address instead.");
        if (request.IsDefault) await ClearDefaults(userId, id);
        Apply(address, request);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int id, int userId)
    {
        var address = await db.Set<Address>().SingleOrDefaultAsync(address => address.Id == id && address.UserId == userId);
        if (address is null) return false;
        if (await db.Orders.AnyAsync(order => order.AddressId == id))
            throw ApiException.Conflict("This address is used by an order and cannot be deleted.");
        db.Remove(address);
        await db.SaveChangesAsync();
        return true;
    }

    private Task<int> ClearDefaults(int userId, int exceptId = 0) => db.Set<Address>()
        .Where(address => address.UserId == userId && address.IsDefault && address.Id != exceptId)
        .ExecuteUpdateAsync(update => update.SetProperty(address => address.IsDefault, false));

    private static void Apply(Address address, AddressRequest request)
    {
        address.RecipientName = request.RecipientName.Trim();
        address.PhoneNumber = request.PhoneNumber.Trim();
        address.AddressLine1 = request.AddressLine1.Trim();
        address.AddressLine2 = request.AddressLine2?.Trim();
        address.City = request.City.Trim();
        address.District = request.District?.Trim();
        address.PostalCode = request.PostalCode?.Trim();
        address.Latitude = request.Latitude;
        address.Longitude = request.Longitude;
        address.IsDefault = request.IsDefault;
    }
}
