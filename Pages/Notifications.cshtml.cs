using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages;

[Authorize]
public class NotificationsModel(INotificationService svc) : AppPageModel
{
    public List<NotificationDto> Items { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Items = await svc.ListAsync(UserId);
    }

    public async Task<IActionResult> OnPostReadAllAsync()
    {
        await svc.MarkAllReadAsync(UserId);
        return RedirectToPage();
    }
}
