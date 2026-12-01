using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Controllers;

[ApiController, Route("api")]
public class PaymentsController(IPaymentService payments) : ControllerBase
{
    /// <summary>Price of renting a listing (a new user gets a welcome discount on the first rental).</summary>
    [HttpGet("listings/{id:int}/rent/quote"), ApiAuthorize(Roles = Roles.Seeker)]
    public Task<QuoteDto> Quote(int id, [FromQuery] int months = 1) => payments.QuoteAsync(id, User.GetUserId(), months);

    /// <summary>Seeker rents the apartment and pays. Test card: 4242 4242 4242 4242.</summary>
    [HttpPost("listings/{id:int}/rent"), ApiAuthorize(Roles = Roles.Seeker)]
    public async Task<ActionResult<PaymentDto>> Rent(int id, RentRequest r)
        => StatusCode(StatusCodes.Status201Created, await payments.RentAsync(id, User.GetUserId(), r));

    /// <summary>Seeker: my payments. Landlord: payments for my listings. Admin: all.</summary>
    [HttpGet("payments"), ApiAuthorize(Roles = $"{Roles.Seeker},{Roles.Landlord},{Roles.Admin}")]
    public Task<List<PaymentDto>> List() => payments.ListAsync(User.GetUserId(), User.IsAdmin(), User.IsInRole(Roles.Landlord));

    [HttpGet("payments/{id:int}"), ApiAuthorize(Roles = $"{Roles.Seeker},{Roles.Landlord},{Roles.Admin}")]
    public Task<PaymentDto> Get(int id) => payments.GetAsync(id, User.GetUserId(), User.IsAdmin());

    [HttpGet("payments/revenue"), ApiAuthorize(Roles = Roles.Admin)]
    public Task<RevenueDto> Revenue() => payments.RevenueAsync();
}
