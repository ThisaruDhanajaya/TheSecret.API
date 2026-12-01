using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Services.Interfaces;
using TheSecret.Services.Implementations;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService, JwtTokenService jwtTokenService, PasswordRecoveryService recovery) : ControllerBase
{
    [HttpPost("forgot-password"), EnableRateLimiting("password-recovery")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await recovery.RequestAsync(request.Email, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Accepted(new { message = "If a customer account exists, a password reset link will be sent." });
    }

    [HttpPost("reset-password"), EnableRateLimiting("password-recovery")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await recovery.ResetAsync(request.Token, request.Password, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return NoContent();
    }
    [HttpPost("register")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public ActionResult<UserResponse> Register(RegisterRequest request)
    {
        var user = authService.Register(request);
        if (user is null)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "An account with this email already exists.");
        }

        return StatusCode(StatusCodes.Status201Created, user);
    }

    [HttpPost("login")]
    public async Task<ActionResult<UserResponse>> Login(LoginRequest request)
    {
        var user = authService.Login(request);
        if (user is null || (CustomerSessionCookies.Scheme(Request) == CustomerSessionCookies.CustomerScheme && user.Role != "Customer"))
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid email or password.");
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.MobilePhone, user.PhoneNumber ?? string.Empty),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim("session_version", authService.SessionVersion),
                new Claim("password_stamp", recovery.CurrentStamp(user.Id)!)
            ],
            CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CustomerSessionCookies.Scheme(Request),
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false, AllowRefresh = false });
        return Ok(user);
    }

    [HttpPost("token")]
    public ActionResult<TokenResponse> Token(LoginRequest request)
    {
        var user = authService.Login(request);
        if (user is null)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid email or password.");
        }

        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        return Ok(jwtTokenService.CreateToken(user));
    }

    [Authorize]
    [HttpGet("me")]
    public ActionResult<UserResponse> Me() => Ok(authService.GetById(
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!)));

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CustomerSessionCookies.Scheme(Request));
        return NoContent();
    }
}
