using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages;

[Authorize(Roles = Roles.Seeker)]
public class FavoritesModel(IFavoriteService favs) : AppPageModel
{
    public List<ListingDto> Items { get; private set; } = [];
    public HashSet<int> Favs { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Items = await favs.ListAsync(UserId);
        Favs = Items.Select(i => i.Id).ToHashSet();
    }

    public async Task<IActionResult> OnPostFavoriteAsync(int id, bool add)
    {
        await TryAsync(() => add ? favs.AddAsync(UserId, id) : favs.RemoveAsync(UserId, id));
        return RedirectToPage();
    }
}
