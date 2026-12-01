using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using RentalPortal.Api.Domain;

namespace RentalPortal.Api.Infrastructure;

public class AppException(string message, int status = 400) : Exception(message)
{
    public int Status { get; } = status;
}
public class NotFoundException(string message = "Not found") : AppException(message, 404);
public class ForbiddenException(string message = "Forbidden") : AppException(message, 403);

public static class PrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal p) =>
        Guid.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : throw new ForbiddenException("Not signed in");
    public static bool IsAdmin(this ClaimsPrincipal p) => p.IsInRole(Roles.Admin);
}

/// <summary>[Authorize] for API endpoints: always uses the JWT bearer scheme (Razor pages use the Identity cookie).</summary>
public class ApiAuthorizeAttribute : AuthorizeAttribute
{
    public ApiAuthorizeAttribute() => AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme;
}

/// <summary>Turns AppException into RFC7807 problem responses.</summary>
public class AppExceptionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try { await next(ctx); }
        catch (AppException ex) when (!ctx.Response.HasStarted)
        {
            ctx.Response.StatusCode = ex.Status;
            await ctx.Response.WriteAsJsonAsync(new { status = ex.Status, title = ex.Message });
        }
    }
}
