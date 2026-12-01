using Microsoft.EntityFrameworkCore;
using RentalPortal.Api.Data;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;

namespace RentalPortal.Api.Services;

public interface IFavoriteService
{
    Task AddAsync(Guid userId, int listingId);
    Task RemoveAsync(Guid userId, int listingId);
    Task<HashSet<int>> IdsAsync(Guid userId);
    Task<List<ListingDto>> ListAsync(Guid userId);
}

public class FavoriteService(AppDbContext db, IListingService listings) : IFavoriteService
{
    public async Task AddAsync(Guid userId, int listingId)
    {
        if (!await db.Listings.AnyAsync(l => l.Id == listingId)) throw new NotFoundException("Listing not found");
        if (await db.Favorites.AnyAsync(f => f.UserId == userId && f.ListingId == listingId)) return; // idempotent
        db.Favorites.Add(new Favorite { UserId = userId, ListingId = listingId });
        await db.SaveChangesAsync();
    }

    public async Task RemoveAsync(Guid userId, int listingId)
    {
        await db.Favorites.Where(f => f.UserId == userId && f.ListingId == listingId).ExecuteDeleteAsync();
    }

    public async Task<HashSet<int>> IdsAsync(Guid userId) =>
        (await db.Favorites.Where(f => f.UserId == userId).Select(f => f.ListingId).ToListAsync()).ToHashSet();

    public async Task<List<ListingDto>> ListAsync(Guid userId)
    {
        var ids = await db.Favorites.Where(f => f.UserId == userId).OrderByDescending(f => f.CreatedAt)
            .Select(f => f.ListingId).ToListAsync();
        var result = new List<ListingDto>();
        foreach (var id in ids)
        {
            try { result.Add(await listings.GetAsync(id)); } catch (NotFoundException) { /* listing was removed */ }
        }
        return result;
    }
}
