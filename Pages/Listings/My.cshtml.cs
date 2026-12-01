using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages.Listings;

[Authorize(Roles = Roles.Landlord)]
public class MyModel(IListingService listings, IInquiryService inquiries, ITokenService tokens, UserManager<AppUser> users) : AppPageModel
{
    public List<ListingDto> Items { get; private set; } = [];
    public List<InquiryDto> Inquiries { get; private set; } = [];
    /// <summary>Short-lived JWT the browser uses to open /ws/inquiries?access_token=…</summary>
    public string WsToken { get; private set; } = "";

    public async Task OnGetAsync()
    {
        Items = await listings.ForLandlordAsync(UserId);
        Inquiries = await inquiries.ForLandlordAsync(UserId);
        var me = await users.GetUserAsync(User);
        WsToken = (await tokens.CreateAsync(me!)).Token;
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        await TryAsync(() => listings.DeleteAsync(id, UserId, false), "Kuulutus eemaldatud.");
        return RedirectToPage();
    }
}
