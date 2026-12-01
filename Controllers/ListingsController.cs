using Microsoft.AspNetCore.Mvc;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Controllers;

[ApiController, Route("api/listings")]
public class ListingsController(IListingService listings, IImageService images, IInquiryService inquiries) : ControllerBase
{
    /// <summary>Search: GET /api/listings?minPrice=&amp;maxPrice=&amp;rooms=&amp;district=&amp;createdAfter=</summary>
    [HttpGet]
    public Task<PagedResult<ListingDto>> Search([FromQuery] ListingFilter filter) => listings.SearchAsync(filter);

    [HttpGet("{id:int}")]
    public Task<ListingDto> Get(int id) => listings.GetAsync(id);

    [HttpGet("districts")]
    public Task<List<string>> Districts() => listings.DistrictsAsync();

    [HttpPost, ApiAuthorize(Roles = $"{Roles.Landlord},{Roles.Admin}")]
    public async Task<ActionResult<ListingDto>> Create(ListingRequest r)
    {
        var dto = await listings.CreateAsync(User.GetUserId(), r);
        return CreatedAtAction(nameof(Get), new { id = dto.Id }, dto);
    }

    [HttpPut("{id:int}"), ApiAuthorize(Roles = $"{Roles.Landlord},{Roles.Admin}")]
    public Task<ListingDto> Update(int id, ListingRequest r) => listings.UpdateAsync(id, User.GetUserId(), User.IsAdmin(), r);

    [HttpDelete("{id:int}"), ApiAuthorize(Roles = $"{Roles.Landlord},{Roles.Admin}")]
    public async Task<IActionResult> Delete(int id)
    {
        await listings.DeleteAsync(id, User.GetUserId(), User.IsAdmin());
        return NoContent();
    }

    /// <summary>Soft-deletes all expired listings. Called hourly by the Worker (Service role).</summary>
    [HttpPost("expire"), ApiAuthorize(Roles = $"{Roles.Service},{Roles.Admin}")]
    public async Task<ExpireResult> Expire() => new(await listings.ExpireAsync());

    /// <summary>Upload one or more images (multipart/form-data, field name "files").</summary>
    [HttpPost("{id:int}/images"), ApiAuthorize(Roles = $"{Roles.Landlord},{Roles.Admin}")]
    [Consumes("multipart/form-data"), RequestSizeLimit(60_000_000)]
    public async Task<ActionResult<List<ImageDto>>> UploadImages(int id, [FromForm] List<IFormFile> files)
    {
        var added = await images.AddAsync(id, User.GetUserId(), User.IsAdmin(), files);
        return StatusCode(StatusCodes.Status201Created, added);
    }

    [HttpDelete("{id:int}/images/{imageId:int}"), ApiAuthorize(Roles = $"{Roles.Landlord},{Roles.Admin}")]
    public async Task<IActionResult> DeleteImage(int id, int imageId)
    {
        await images.DeleteAsync(id, imageId, User.GetUserId(), User.IsAdmin());
        return NoContent();
    }

    /// <summary>Seeker sends an inquiry to the landlord; the landlord gets it instantly over WebSocket.</summary>
    [HttpPost("{id:int}/inquiries"), ApiAuthorize(Roles = Roles.Seeker)]
    public async Task<ActionResult<InquiryDto>> Inquire(int id, InquiryRequest r)
        => StatusCode(StatusCodes.Status201Created, await inquiries.CreateAsync(id, User.GetUserId(), r));
}
