using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages.Payments;

/// <summary>Only a seeker (regular registered user) can rent an apartment.</summary>
[Authorize(Roles = Roles.Seeker)]
public class CheckoutModel(IListingService listings, IPaymentService payments) : AppPageModel
{
    public ListingDto Listing { get; private set; } = null!;
    public QuoteDto Quote { get; private set; } = null!;
    [BindProperty] public RentRequest Rent { get; set; } = new() { StartDate = DateOnly.FromDateTime(DateTime.Today.AddDays(7)), Months = 12 };

    public async Task<IActionResult> OnGetAsync(int id) => await Load(id) ?? Page();

    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (await Load(id) is { } bad) return bad;
        if (!ModelState.IsValid) return Page();
        try
        {
            var p = await payments.RentAsync(id, UserId, Rent);
            TempData["Ok"] = "Makse õnnestus! Korter on üüritud.";
            return RedirectToPage("Receipt", new { id = p.Id });
        }
        catch (AppException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return Page();
        }
    }

    private async Task<IActionResult?> Load(int id)
    {
        try
        {
            Listing = await listings.GetAsync(id);
            Quote = await payments.QuoteAsync(id, UserId, Rent.Months);
        }
        catch (NotFoundException) { return NotFound(); }
        catch (AppException ex)
        {
            TempData["Err"] = ex.Message;
            return RedirectToPage("/Listings/Details", new { id });
        }
        return null;
    }
}
