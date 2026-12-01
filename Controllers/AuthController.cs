using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Controllers;

[ApiController, Route("api/auth")]
public class AuthController(IAuthService auth) : ControllerBase
{
    /// <summary>Register as Landlord or Seeker and receive a JWT.</summary>
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest r) => await auth.RegisterAsync(r);

    /// <summary>Log in and receive a JWT (also used by the Service account of the Worker).</summary>
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest r) => await auth.LoginAsync(r);
}
