using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Pages.Payments;

[Authorize(Roles = $"{Roles.Seeker},{Roles.Landlord},{Roles.Admin}")]
public class ReceiptModel(IPaymentService payments) : AppPageModel
{
    public PaymentDto Payment { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        try { Payment = await payments.GetAsync(id, UserId, User.IsAdmin()); }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
        return Page();
    }
}
