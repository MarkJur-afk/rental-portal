using RentalPortal.Api.Dtos;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages;

public class StatsModel(IStatsService stats) : AppPageModel
{
    public List<DistrictStatDto> Items { get; private set; } = [];
    public async Task OnGetAsync() => Items = await stats.PricePerM2ByDistrictAsync();
}
