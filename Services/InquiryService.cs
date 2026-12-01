using Microsoft.EntityFrameworkCore;
using RentalPortal.Api.Data;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;

namespace RentalPortal.Api.Services;

/// <summary>Pushes a freshly saved inquiry to the landlord (implemented over WebSocket).</summary>
public interface IInquiryNotifier
{
    Task InquiryReceivedAsync(Guid landlordId, InquiryDto inquiry);
}

public interface IInquiryService
{
    Task<InquiryDto> CreateAsync(int listingId, Guid seekerId, InquiryRequest r);
    Task<List<InquiryDto>> ForLandlordAsync(Guid landlordId);
}

public class InquiryService(AppDbContext db, IInquiryNotifier notifier) : IInquiryService
{
    public async Task<InquiryDto> CreateAsync(int listingId, Guid seekerId, InquiryRequest r)
    {
        var listing = await db.Listings.FirstOrDefaultAsync(l => l.Id == listingId)
                      ?? throw new NotFoundException("Listing not found");
        if (listing.LandlordId == seekerId) throw new AppException("You cannot send an inquiry to your own listing");

        var inquiry = new Inquiry
        {
            ListingId = listingId, SeekerId = seekerId,
            Message = r.Message.Trim(), ContactPhone = r.ContactPhone?.Trim() ?? "",
        };
        db.Inquiries.Add(inquiry);
        await db.SaveChangesAsync();

        var seeker = await db.Users.AsNoTracking().FirstAsync(u => u.Id == seekerId);
        var dto = new InquiryDto(inquiry.Id, listingId, listing.Title, seekerId, seeker.DisplayName,
            seeker.Email ?? "", inquiry.Message, inquiry.ContactPhone, inquiry.CreatedAt);

        // pushed only after the data is saved
        try { await notifier.InquiryReceivedAsync(listing.LandlordId, dto); }
        catch (Exception) { /* a dead socket must never fail the request; inquiry is already stored */ }
        return dto;
    }

    public Task<List<InquiryDto>> ForLandlordAsync(Guid landlordId) =>
        db.Inquiries.AsNoTracking().IgnoreQueryFilters()
            .Where(i => i.Listing!.LandlordId == landlordId)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new InquiryDto(i.Id, i.ListingId, i.Listing!.Title, i.SeekerId, i.Seeker!.DisplayName,
                i.Seeker.Email ?? "", i.Message, i.ContactPhone, i.CreatedAt))
            .ToListAsync();
}
