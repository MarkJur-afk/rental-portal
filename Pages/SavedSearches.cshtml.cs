using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages;

[Authorize(Roles = Roles.Seeker)]
public class SavedSearchesModel(ISavedSearchService svc, IListingService listings) : AppPageModel
{
    public List<SavedSearchDto> Items { get; private set; } = [];
    public List<string> Districts { get; private set; } = [];
    [BindProperty] public SavedSearchRequest Input { get; set; } = new();

    private async Task LoadAsync()
    {
        Items = await svc.ListAsync(UserId, false);
        Districts = await listings.DistrictsAsync();
    }

    public Task OnGetAsync() => LoadAsync();

    public async Task<IActionResult> OnPostCreateAsync()
    {
        if (ModelState.IsValid && await TryAsync(() => svc.CreateAsync(UserId, Input), "Otsing salvestatud.")) return RedirectToPage();
        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        await TryAsync(() => svc.DeleteAsync(id, UserId), "Otsing kustutatud.");
        return RedirectToPage();
    }
}
