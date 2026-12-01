using Microsoft.EntityFrameworkCore;
using RentalPortal.Api.Data;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;

namespace RentalPortal.Api.Services;

public interface ISavedSearchService
{
    Task<List<SavedSearchDto>> ListAsync(Guid userId, bool all);
    Task<SavedSearchDto> GetAsync(int id, Guid userId, bool all);
    Task<SavedSearchDto> CreateAsync(Guid userId, SavedSearchRequest r);
    Task<SavedSearchDto> UpdateAsync(int id, Guid userId, SavedSearchRequest r);
    Task DeleteAsync(int id, Guid userId);
    Task MarkNotifiedAsync(int id, DateTime lastNotifiedAt);
}

public class SavedSearchService(AppDbContext db) : ISavedSearchService
{
    private static SavedSearchDto ToDto(SavedSearch s) => new(s.Id, s.UserId, s.Name, s.MinPrice, s.MaxPrice,
        s.Rooms, s.District, s.CreatedAt, s.LastNotifiedAt);

    public async Task<List<SavedSearchDto>> ListAsync(Guid userId, bool all) =>
        (await db.SavedSearches.AsNoTracking().Where(s => all || s.UserId == userId).OrderBy(s => s.Id).ToListAsync())
        .Select(ToDto).ToList();

    public async Task<SavedSearchDto> GetAsync(int id, Guid userId, bool all)
    {
        var s = await db.SavedSearches.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id)
                ?? throw new NotFoundException("Saved search not found");
        if (!all && s.UserId != userId) throw new ForbiddenException();
        return ToDto(s);
    }

    public async Task<SavedSearchDto> CreateAsync(Guid userId, SavedSearchRequest r)
    {
        Validate(r);
        var s = new SavedSearch { UserId = userId };
        Apply(s, r);
        db.SavedSearches.Add(s);
        await db.SaveChangesAsync();
        return ToDto(s);
    }

    public async Task<SavedSearchDto> UpdateAsync(int id, Guid userId, SavedSearchRequest r)
    {
        Validate(r);
        var s = await db.SavedSearches.FirstOrDefaultAsync(x => x.Id == id) ?? throw new NotFoundException("Saved search not found");
        if (s.UserId != userId) throw new ForbiddenException();
        Apply(s, r);
        await db.SaveChangesAsync();
        return ToDto(s);
    }

    public async Task DeleteAsync(int id, Guid userId)
    {
        var s = await db.SavedSearches.FirstOrDefaultAsync(x => x.Id == id) ?? throw new NotFoundException("Saved search not found");
        if (s.UserId != userId) throw new ForbiddenException();
        db.SavedSearches.Remove(s);
        await db.SaveChangesAsync();
    }

    public async Task MarkNotifiedAsync(int id, DateTime lastNotifiedAt)
    {
        var s = await db.SavedSearches.FirstOrDefaultAsync(x => x.Id == id) ?? throw new NotFoundException("Saved search not found");
        // never move the watermark backwards
        if (lastNotifiedAt > s.LastNotifiedAt) s.LastNotifiedAt = lastNotifiedAt;
        await db.SaveChangesAsync();
    }

    private static void Validate(SavedSearchRequest r)
    {
        if (r.MinPrice is { } a && r.MaxPrice is { } b && a > b) throw new AppException("MinPrice cannot exceed MaxPrice");
    }

    private static void Apply(SavedSearch s, SavedSearchRequest r)
    {
        s.Name = r.Name.Trim();
        s.MinPrice = r.MinPrice;
        s.MaxPrice = r.MaxPrice;
        s.Rooms = r.Rooms;
        s.District = string.IsNullOrWhiteSpace(r.District) ? null : r.District.Trim();
    }
}
