using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.DTOs.Returns;
using TheSecret.Models.DTOs.Users;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class CustomerAccountService(ApplicationDbContext db, TimeProvider clock)
{
    public async Task<UserResponse?> UpdateProfileAsync(int userId, UpdateCustomerProfileRequest request, CancellationToken cancellationToken = default)
    {
        Validator.ValidateObject(request, new ValidationContext(request), validateAllProperties: true);
        if (string.IsNullOrWhiteSpace(request.FullName)) throw new ValidationException("Please enter your full name.");
        if (request.DateOfBirth > DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime))
            throw new ValidationException("Date of birth cannot be in the future.");
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId && u.Role == "Customer" && u.IsActive, cancellationToken);
        if (user is null) return null;
        user.FullName = request.FullName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        user.DateOfBirth = request.DateOfBirth;
        await db.SaveChangesAsync(cancellationToken);
        return new(user.Id, user.FullName, user.Email, user.PhoneNumber, user.Role, user.DateOfBirth);
    }

    public async Task<IReadOnlyList<CustomerReturnResponse>> ReturnsAsync(int userId, int? beforeId, int limit, CancellationToken cancellationToken = default) =>
        await db.CustomerReturnRequests.AsNoTracking().Where(r => r.UserId == userId && (!beforeId.HasValue || r.Id < beforeId.Value))
            .OrderByDescending(r => r.Id).Take(Math.Clamp(limit, 1, 100))
            .Select(r => new CustomerReturnResponse(r.Id, r.OrderId, r.Reason, r.Status, r.CreatedAt)).ToListAsync(cancellationToken);

    public async Task<CustomerReturnResponse?> ReturnAsync(int userId, int id, CancellationToken cancellationToken = default) =>
        await db.CustomerReturnRequests.AsNoTracking().Where(r => r.UserId == userId && r.Id == id)
            .Select(r => new CustomerReturnResponse(r.Id, r.OrderId, r.Reason, r.Status, r.CreatedAt)).SingleOrDefaultAsync(cancellationToken);

    public async Task<CustomerReturnResponse?> CreateReturnAsync(int userId, CreateCustomerReturnRequest request, CancellationToken cancellationToken = default)
    {
        Validator.ValidateObject(request, new ValidationContext(request), validateAllProperties: true);
        var reason = request.Reason.Trim();
        if (reason.Length < 10) throw new ValidationException("Please describe the reason in at least 10 characters.");
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.Role == "Customer" && u.IsActive, cancellationToken)) return null;
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == request.OrderId && o.UserId == userId, cancellationToken);
        if (order is null) return null;
        if (order.Status != "Delivered") throw new ValidationException("Return requests can be submitted after an order has been delivered or collected.");
        if (await db.CustomerReturnRequests.AnyAsync(r => r.OrderId == order.Id, cancellationToken))
            throw new InvalidOperationException("A return request has already been submitted for this order.");
        var record = new CustomerReturnRequest { UserId = userId, OrderId = order.Id, Reason = reason, CreatedAt = clock.GetUtcNow().UtcDateTime };
        db.CustomerReturnRequests.Add(record);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.Entry(record).State = EntityState.Detached;
            throw new InvalidOperationException("A return request has already been submitted for this order.");
        }
        return new(record.Id, record.OrderId, record.Reason, record.Status, record.CreatedAt);
    }
}
