using Microsoft.AspNetCore.Authorization;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages.Payments;

[Authorize(Roles = $"{Roles.Seeker},{Roles.Landlord},{Roles.Admin}")]
public class IndexModel(IPaymentService payments) : AppPageModel
{
    public List<PaymentDto> Items { get; private set; } = [];
    public RevenueDto? Revenue { get; private set; }
    public bool IsAdmin => User.IsAdmin();
    public bool IsLandlord => User.IsInRole(Roles.Landlord) && !IsAdmin;

    public async Task OnGetAsync()
    {
        Items = await payments.ListAsync(UserId, IsAdmin, IsLandlord);
        if (IsAdmin) Revenue = await payments.RevenueAsync();
    }
}
