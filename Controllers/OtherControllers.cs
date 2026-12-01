using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Controllers;

[ApiController, Route("api/favorites"), ApiAuthorize(Roles = Roles.Seeker)]
public class FavoritesController(IFavoriteService favs) : ControllerBase
{
    [HttpGet] public Task<List<ListingDto>> List() => favs.ListAsync(User.GetUserId());

    [HttpPost("{listingId:int}")]
    public async Task<IActionResult> Add(int listingId) { await favs.AddAsync(User.GetUserId(), listingId); return NoContent(); }

    [HttpDelete("{listingId:int}")]
    public async Task<IActionResult> Remove(int listingId) { await favs.RemoveAsync(User.GetUserId(), listingId); return NoContent(); }
}

[ApiController, Route("api/inquiries"), ApiAuthorize(Roles = $"{Roles.Landlord},{Roles.Admin}")]
public class InquiriesController(IInquiryService inquiries) : ControllerBase
{
    /// <summary>Inquiries received on the signed-in landlord's listings.</summary>
    [HttpGet] public Task<List<InquiryDto>> Mine() => inquiries.ForLandlordAsync(User.GetUserId());
}

[ApiController, Route("api/saved-searches")]
public class SavedSearchesController(ISavedSearchService svc) : ControllerBase
{
    // Seeker: own searches. Service: all searches (the Worker iterates over them).
    [HttpGet, ApiAuthorize(Roles = $"{Roles.Seeker},{Roles.Service},{Roles.Admin}")]
    public Task<List<SavedSearchDto>> List() => svc.ListAsync(User.GetUserId(), User.IsInRole(Roles.Service));

    [HttpGet("{id:int}"), ApiAuthorize(Roles = $"{Roles.Seeker},{Roles.Service}")]
    public Task<SavedSearchDto> Get(int id) => svc.GetAsync(id, User.GetUserId(), User.IsInRole(Roles.Service));

    [HttpPost, ApiAuthorize(Roles = Roles.Seeker)]
    public async Task<ActionResult<SavedSearchDto>> Create(SavedSearchRequest r)
    {
        var dto = await svc.CreateAsync(User.GetUserId(), r);
        return CreatedAtAction(nameof(Get), new { id = dto.Id }, dto);
    }

    [HttpPut("{id:int}"), ApiAuthorize(Roles = Roles.Seeker)]
    public Task<SavedSearchDto> Update(int id, SavedSearchRequest r) => svc.UpdateAsync(id, User.GetUserId(), r);

    [HttpDelete("{id:int}"), ApiAuthorize(Roles = Roles.Seeker)]
    public async Task<IActionResult> Delete(int id) { await svc.DeleteAsync(id, User.GetUserId()); return NoContent(); }

    /// <summary>Worker moves the "last notified" watermark after notifying.</summary>
    [HttpPatch("{id:int}/notified"), ApiAuthorize(Roles = Roles.Service)]
    public async Task<IActionResult> Notified(int id, NotifiedRequest r) { await svc.MarkNotifiedAsync(id, r.LastNotifiedAt.ToUniversalTime()); return NoContent(); }
}

[ApiController, Route("api/notifications")]
public class NotificationsController(INotificationService svc) : ControllerBase
{
    [HttpPost, ApiAuthorize(Roles = Roles.Service)]
    public async Task<ActionResult<NotificationDto>> Create(NotificationRequest r)
        => StatusCode(StatusCodes.Status201Created, await svc.CreateAsync(r));

    [HttpGet, ApiAuthorize(Roles = $"{Roles.Seeker},{Roles.Landlord},{Roles.Admin}")]
    public Task<List<NotificationDto>> Mine() => svc.ListAsync(User.GetUserId());

    [HttpPost("read-all"), ApiAuthorize(Roles = $"{Roles.Seeker},{Roles.Landlord},{Roles.Admin}")]
    public async Task<IActionResult> ReadAll() { await svc.MarkAllReadAsync(User.GetUserId()); return NoContent(); }
}

[ApiController, Route("api/stats")]
public class StatsController(IStatsService stats) : ControllerBase
{
    /// <summary>Average rent per m² by district.</summary>
    [HttpGet("price-per-m2")] public Task<List<DistrictStatDto>> PricePerM2() => stats.PricePerM2ByDistrictAsync();
}
