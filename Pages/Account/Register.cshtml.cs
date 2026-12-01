using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;

namespace RentalPortal.Api.Pages.Account;

public class RegisterModel(UserManager<AppUser> users, SignInManager<AppUser> signIn) : AppPageModel
{
    [BindProperty, Required, MaxLength(100)] public string DisplayName { get; set; } = "";
    [BindProperty, Required, EmailAddress] public string Email { get; set; } = "";
    [BindProperty, Required, MinLength(6), DataType(DataType.Password)] public string Password { get; set; } = "";
    [BindProperty, Required] public string Role { get; set; } = Roles.Seeker;

    public async Task<IActionResult> OnPostAsync()
    {
        if (!Roles.Registerable.Contains(Role)) ModelState.AddModelError(nameof(Role), "Vale roll");
        if (!ModelState.IsValid) return Page();
        var u = new AppUser { UserName = Email, Email = Email, DisplayName = DisplayName.Trim() };
        var res = await users.CreateAsync(u, Password);
        if (!res.Succeeded)
        {
            foreach (var e in res.Errors) ModelState.AddModelError("", e.Description);
            return Page();
        }
        await users.AddToRoleAsync(u, Role);
        await signIn.SignInAsync(u, isPersistent: true);
        return Redirect("/");
    }
}
