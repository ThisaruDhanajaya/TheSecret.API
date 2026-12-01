using TheSecret.Models.DTOs.Auth;

namespace TheSecret.Services.Interfaces;

public interface IAuthService
{
    string SessionVersion { get; }

    // A null result means the email address is already registered.
    UserResponse? Register(RegisterRequest request);

    // A null result means the email or password is incorrect.
    UserResponse? Login(LoginRequest request);

    UserResponse? GetById(int id);
}
