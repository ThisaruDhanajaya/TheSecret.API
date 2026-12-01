using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;

namespace TheSecret.Services.Implementations;

public sealed class AuthService(
    ApplicationDbContext db,
    IPasswordHasher<User> passwordHasher,
    AuthSession session) : IAuthService
{
    public string SessionVersion => session.Version;

    public UserResponse? Register(RegisterRequest request)
    {
        var email = request.Email.Trim();
        var normalizedEmail = NormalizeEmail(email);
        if (db.Users.Any(user => EF.Property<string>(user, "NormalizedEmail") == normalizedEmail))
        {
            return null;
        }

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = email,
            PhoneNumber = request.PhoneNumber?.Trim(),
            Role = "Customer"
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException exception) when (IsDuplicateEmail(exception))
        {
            // The unique index also protects simultaneous registration requests.
            db.Entry(user).State = EntityState.Detached;
            return null;
        }

        return ToResponse(user);
    }

    public UserResponse? Login(LoginRequest request)
    {
        var normalizedEmail = NormalizeEmail(request.Email);
        var user = db.Users.SingleOrDefault(user =>
            EF.Property<string>(user, "NormalizedEmail") == normalizedEmail && user.IsActive);
        if (user is null)
        {
            return null;
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
            db.SaveChanges();
        }

        return ToResponse(user);
    }

    public UserResponse? GetById(int id)
    {
        var user = db.Users.AsNoTracking().SingleOrDefault(user => user.Id == id && user.IsActive);
        return user is null ? null : ToResponse(user);
    }

    internal static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();

    internal static bool IsDuplicateEmail(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };

    private static UserResponse ToResponse(User user) =>
        new(user.Id, user.FullName, user.Email, user.PhoneNumber, user.Role, user.DateOfBirth);
}
