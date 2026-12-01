using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;

namespace RentalPortal.Api.Services;

public class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "RentalPortal";
    public string Audience { get; set; } = "RentalPortal";
    public int ExpiryMinutes { get; set; } = 60;
}

public interface ITokenService
{
    Task<AuthResponse> CreateAsync(AppUser user);
}

public class TokenService(UserManager<AppUser> users, IOptions<JwtOptions> opts) : ITokenService
{
    public async Task<AuthResponse> CreateAsync(AppUser user)
    {
        var o = opts.Value;
        var roles = (await users.GetRolesAsync(user)).ToArray();
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Email, user.Email ?? ""),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.Key));
        var expires = DateTime.UtcNow.AddMinutes(o.ExpiryMinutes);
        var jwt = new JwtSecurityToken(o.Issuer, o.Audience, claims, expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new AuthResponse(new JwtSecurityTokenHandler().WriteToken(jwt), expires, user.Id,
            user.Email ?? "", user.DisplayName, roles);
    }
}

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest r);
    Task<AuthResponse> LoginAsync(LoginRequest r);
}

public class AuthService(UserManager<AppUser> users, ITokenService tokens) : IAuthService
{
    public async Task<AuthResponse> RegisterAsync(RegisterRequest r)
    {
        if (!Roles.Registerable.Contains(r.Role)) throw new AppException("Role must be Landlord or Seeker");
        var user = new AppUser { UserName = r.Email, Email = r.Email, DisplayName = r.DisplayName.Trim() };
        var res = await users.CreateAsync(user, r.Password);
        if (!res.Succeeded) throw new AppException(string.Join("; ", res.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, r.Role);
        return await tokens.CreateAsync(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest r)
    {
        var user = await users.FindByEmailAsync(r.Email);
        if (user is null || !await users.CheckPasswordAsync(user, r.Password))
        {
            if (user is not null) await users.AccessFailedAsync(user);
            throw new AppException("Invalid email or password", 401);
        }
        if (await users.IsLockedOutAsync(user)) throw new AppException("Account locked, try again later", 401);
        await users.ResetAccessFailedCountAsync(user);
        return await tokens.CreateAsync(user);
    }
}
