using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages.Listings;

[Authorize(Roles = $"{Roles.Landlord},{Roles.Admin}")]
public class CreateModel(IListingService listings, IImageService images) : AppPageModel
{
    [BindProperty] public ListingRequest Input { get; set; } = new();
    [BindProperty] public List<IFormFile> Files { get; set; } = [];

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        try
        {
            var dto = await listings.CreateAsync(UserId, Input);
            if (Files.Any(f => f.Length > 0))
                await images.AddAsync(dto.Id, UserId, User.IsInRole(Roles.Admin), Files);
            TempData["NewId"] = dto.Id;
            TempData["NewTitle"] = dto.Title;
            return RedirectToPage("My");
        }
        catch (Infrastructure.AppException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return Page();
        }
    }
}
