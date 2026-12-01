using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages.Listings;

[Authorize(Roles = $"{Roles.Landlord},{Roles.Admin}")]
public class EditModel(IListingService listings, IImageService images) : AppPageModel
{
    [BindProperty] public ListingRequest Input { get; set; } = new();
    public ListingDto Listing { get; private set; } = null!;

    private async Task<bool> LoadAsync(int id)
    {
        try { Listing = await listings.GetAsync(id); } catch (NotFoundException) { return false; }
        return Listing.LandlordId == UserId || User.IsInRole(Roles.Admin);
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadAsync(id)) return NotFound();
        Input = new ListingRequest
        {
            Title = Listing.Title, City = Listing.City, District = Listing.District, Address = Listing.Address,
            Price = Listing.Price, Rooms = Listing.Rooms, AreaM2 = Listing.AreaM2, Description = Listing.Description,
            Floor = Listing.Floor, TotalFloors = Listing.TotalFloors, BuildYear = Listing.BuildYear, EnergyClass = Listing.EnergyClass,
            Latitude = Listing.Latitude, Longitude = Listing.Longitude,
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (!await LoadAsync(id)) return NotFound();
        if (!ModelState.IsValid) return Page();
        if (await TryAsync(() => listings.UpdateAsync(id, UserId, User.IsInRole(Roles.Admin), Input), "Salvestatud."))
            return RedirectToPage(new { id });
        return Page();
    }

    public async Task<IActionResult> OnPostUploadAsync(int id, List<IFormFile> files)
    {
        await TryAsync(() => images.AddAsync(id, UserId, User.IsInRole(Roles.Admin), files), "Pildid lisatud.");
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostDeleteImageAsync(int id, int imageId)
    {
        await TryAsync(() => images.DeleteAsync(id, imageId, UserId, User.IsInRole(Roles.Admin)), "Pilt kustutatud.");
        return RedirectToPage(new { id });
    }
}
