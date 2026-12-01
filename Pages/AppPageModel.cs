using Microsoft.AspNetCore.Mvc.RazorPages;
using RentalPortal.Api.Infrastructure;

namespace RentalPortal.Api.Pages;

public abstract class AppPageModel : PageModel
{
    protected Guid UserId => User.GetUserId();

    /// <summary>Runs an action; service errors become a flash message instead of a 500.</summary>
    protected async Task<bool> TryAsync(Func<Task> action, string? ok = null)
    {
        try
        {
            await action();
            if (ok is not null) TempData["Ok"] = ok;
            return true;
        }
        catch (AppException ex)
        {
            TempData["Err"] = ex.Message;
            return false;
        }
    }
}
