using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages;

/// <summary>Home page: curated "hot offers" instead of a plain list.</summary>
public class IndexModel(IListingService listings, IStatsService stats, IFavoriteService favs) : AppPageModel
{
    public int Total { get; private set; }
    public ListingDto? Deal { get; private set; }
    public List<ListingDto> Hot { get; private set; } = [];
    public List<ListingDto> Cheapest { get; private set; } = [];
    public List<ListingDto> Newest { get; private set; } = [];
    public List<ListingDto> Luxury { get; private set; } = [];
    public List<DistrictStatDto> Districts { get; private set; } = [];
    public List<string> DistrictNames { get; private set; } = [];
    /// <summary>listing id -> how many % its €/m² is below the district average</summary>
    public Dictionary<int, int> Discounts { get; private set; } = [];
    public HashSet<int>? Favs { get; private set; }

    public async Task OnGetAsync()
    {
        var all = (await listings.SearchAsync(new ListingFilter { PageSize = 500 })).Items;
        Districts = await stats.PricePerM2ByDistrictAsync();
        Total = all.Count;
        DistrictNames = Districts.Select(d => d.District).OrderBy(d => d).ToList();

        var avg = Districts.ToDictionary(d => (d.City, d.District), d => d.AvgPricePerM2);
        foreach (var l in all)
            if (avg.TryGetValue((l.City, l.District), out var a) && a > 0)
                Discounts[l.Id] = (int)Math.Round((1 - l.PricePerM2 / a) * 100);

        // "hot" = the biggest price-per-m² discount against its own district
        Hot = all.OrderByDescending(l => Discounts.GetValueOrDefault(l.Id)).ThenBy(l => l.Price).Take(9).ToList();
        // the banner deal should be a proper apartment, not a stripped-down room
        Deal = all.Where(l => l.Images.Count > 0 && l.Rooms >= 2 && Discounts.GetValueOrDefault(l.Id) > 0)
            .OrderByDescending(l => Discounts[l.Id]).FirstOrDefault();
        Hot = all.OrderByDescending(l => Discounts.GetValueOrDefault(l.Id)).ThenBy(l => l.Price).Take(9).ToList();
        Hot = Hot.Where(h => h.Id != Deal?.Id).Take(8).ToList();
        Cheapest = all.OrderBy(l => l.Price).Take(4).ToList();
        Newest = all.OrderByDescending(l => l.CreatedAt).Take(4).ToList();
        Luxury = all.OrderByDescending(l => l.Price).Take(4).ToList();

        if (User.IsInRole(Roles.Seeker)) Favs = await favs.IdsAsync(UserId);
    }

    public async Task<IActionResult> OnPostFavoriteAsync(int id, bool add)
    {
        if (!User.IsInRole(Roles.Seeker)) return Forbid();
        await TryAsync(() => add ? favs.AddAsync(UserId, id) : favs.RemoveAsync(UserId, id));
        return RedirectToPage();
    }
}
