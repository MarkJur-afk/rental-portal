using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages.Listings;

public class IndexModel(IListingService listings, IFavoriteService favs, ISavedSearchService searches) : AppPageModel
{
    [BindProperty(SupportsGet = true)] public decimal? MinPrice { get; set; }
    [BindProperty(SupportsGet = true)] public decimal? MaxPrice { get; set; }
    [BindProperty(SupportsGet = true)] public int? Rooms { get; set; }
    [BindProperty(SupportsGet = true)] public string? District { get; set; }
    [BindProperty(SupportsGet = true)] public string? Sort { get; set; }
    [BindProperty(SupportsGet = true)] public int PageNo { get; set; } = 1;

    public PagedResult<ListingDto> Result { get; private set; } = new([], 0, 1, 12);
    public List<string> Districts { get; private set; } = [];
    public HashSet<int>? Favs { get; private set; }

    public async Task OnGetAsync()
    {
        Districts = await listings.DistrictsAsync();
        Result = await listings.SearchAsync(new ListingFilter
        {
            MinPrice = MinPrice, MaxPrice = MaxPrice, Rooms = Rooms, District = District, Sort = Sort, Page = PageNo, PageSize = 12,
        });
        if (User.IsInRole(Roles.Seeker)) Favs = await favs.IdsAsync(UserId);
    }

    public async Task<IActionResult> OnPostFavoriteAsync(int id, bool add)
    {
        if (!User.IsInRole(Roles.Seeker)) return Forbid();
        await TryAsync(() => add ? favs.AddAsync(UserId, id) : favs.RemoveAsync(UserId, id));
        return RedirectToPage(new { MinPrice, MaxPrice, Rooms, District, Sort, PageNo });
    }

    public async Task<IActionResult> OnPostSaveSearchAsync(string name)
    {
        if (!User.IsInRole(Roles.Seeker)) return Forbid();
        if (string.IsNullOrWhiteSpace(name)) name = District ?? "Minu otsing";
        await TryAsync(() => searches.CreateAsync(UserId, new SavedSearchRequest
        { Name = name, MinPrice = MinPrice, MaxPrice = MaxPrice, Rooms = Rooms, District = District }),
            "Otsing salvestatud – saad teate uutest kuulutustest.");
        return RedirectToPage(new { MinPrice, MaxPrice, Rooms, District, Sort, PageNo });
    }
}
