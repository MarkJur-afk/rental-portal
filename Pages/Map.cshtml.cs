using System.Text.Json;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages;

public class MapModel(IListingService listings) : AppPageModel
{
    public string PointsJson { get; private set; } = "[]";

    public async Task OnGetAsync()
    {
        var all = await listings.SearchAsync(new ListingFilter { PageSize = 500 });
        var pts = all.Items.Where(l => l.Latitude is not null && l.Longitude is not null)
            .Select(l => new { l.Id, l.Title, l.District, l.Price, l.Rooms, l.AreaM2, lat = l.Latitude, lng = l.Longitude });
        PointsJson = JsonSerializer.Serialize(pts); // Razor HTML-encodes on output; we write it through Html.Raw only after escaping '<'
        PointsJson = PointsJson.Replace("<", "\\u003c");
    }
}
