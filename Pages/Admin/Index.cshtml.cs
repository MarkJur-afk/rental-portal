using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RentalPortal.Api.Data;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages.Admin;

[Authorize(Roles = Roles.Admin)]
public class IndexModel(AppDbContext db, UserManager<AppUser> users, IListingService listings) : AppPageModel
{
    public record UserRow(Guid Id, string Email, string Name, string Roles, bool Locked);
    public List<UserRow> Users { get; private set; } = [];
    public List<ListingDto> Listings { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var all = await db.Users.AsNoTracking().OrderBy(u => u.Email).ToListAsync();
        foreach (var u in all)
            Users.Add(new UserRow(u.Id, u.Email ?? "", u.DisplayName, string.Join(", ", await users.GetRolesAsync(u)),
                u.LockoutEnd > DateTimeOffset.UtcNow));
        Listings = (await listings.SearchAsync(new ListingFilter { PageSize = 200 })).Items;
    }

    public async Task<IActionResult> OnPostDeleteListingAsync(int id)
    {
        await TryAsync(() => listings.DeleteAsync(id, UserId, true), "Kuulutus eemaldatud.");
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleLockAsync(Guid id)
    {
        var u = await users.FindByIdAsync(id.ToString());
        if (u is null || u.Id == UserId) return RedirectToPage();
        var locked = u.LockoutEnd > DateTimeOffset.UtcNow;
        await users.SetLockoutEnabledAsync(u, true);
        await users.SetLockoutEndDateAsync(u, locked ? null : DateTimeOffset.UtcNow.AddYears(100));
        TempData["Ok"] = locked ? "Konto lukust lahti." : "Konto lukustatud.";
        return RedirectToPage();
    }
}
