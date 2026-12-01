
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using TheSecret.Services.Interfaces;
using TheSecret.Models.DTOs.Users;
using System.ComponentModel.DataAnnotations;
using TheSecret.Services.Implementations;

namespace TheSecret.API.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public class UsersController(IAuthService auth, CustomerAccountService accounts) : ControllerBase
{
    [HttpGet("me")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult GetMyProfile()
    {
        var user = auth.GetById(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!));
        return user is null ? NotFound() : Ok(new UserProfileResponse
        {
            Id = user.Id, FullName = user.FullName, Email = user.Email,
            PhoneNumber = user.PhoneNumber, Role = user.Role, DateOfBirth = user.DateOfBirth
        });
    }

    [HttpPut("me")]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> UpdateMyProfile(UpdateCustomerProfileRequest request, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        try
        {
            var user = await accounts.UpdateProfileAsync(userId, request, cancellationToken);
            Response.Headers.CacheControl = "no-store";
            return user is null ? NotFound() : Ok(user);
        }
        catch (ValidationException exception) { return Problem(statusCode: 400, title: exception.Message); }
    }
}
