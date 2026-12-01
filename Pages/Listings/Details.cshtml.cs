using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages.Listings;

public class DetailsModel(IListingService listings, IFavoriteService favs, IInquiryService inquiries) : AppPageModel
{
    public ListingDto Listing { get; private set; } = null!;
    public bool IsFavorite { get; private set; }
    [BindProperty] public InquiryRequest Inquiry { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await Load(id)) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostFavoriteAsync(int id, bool add)
    {
        if (!User.IsInRole(Roles.Seeker)) return Forbid();
        await TryAsync(() => add ? favs.AddAsync(UserId, id) : favs.RemoveAsync(UserId, id));
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostInquiryAsync(int id)
    {
        if (!User.IsInRole(Roles.Seeker)) return Forbid();
        if (!await Load(id)) return NotFound();
        if (!ModelState.IsValid) return Page();
        await TryAsync(() => inquiries.CreateAsync(id, UserId, Inquiry), "Päring saadetud üürileandjale.");
        return RedirectToPage(new { id });
    }

    private async Task<bool> Load(int id)
    {
        try { Listing = await listings.GetAsync(id); }
        catch (Infrastructure.NotFoundException) { return false; }
        if (User.IsInRole(Roles.Seeker)) IsFavorite = (await favs.IdsAsync(UserId)).Contains(id);
        return true;
    }
}
