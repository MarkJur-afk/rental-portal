using Microsoft.EntityFrameworkCore;
using RentalPortal.Api.Data;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;

namespace RentalPortal.Api.Services;

public interface IListingService
{
    Task<PagedResult<ListingDto>> SearchAsync(ListingFilter f);
    Task<ListingDto> GetAsync(int id);
    Task<List<ListingDto>> ForLandlordAsync(Guid landlordId);
    Task<ListingDto> CreateAsync(Guid landlordId, ListingRequest r);
    Task<ListingDto> UpdateAsync(int id, Guid userId, bool isAdmin, ListingRequest r);
    Task DeleteAsync(int id, Guid userId, bool isAdmin);
    Task<int> ExpireAsync();
    Task<List<string>> DistrictsAsync();
}

public class ListingService(AppDbContext db) : IListingService
{
    private static ListingDto ToDto(Listing l) => new(
        l.Id, l.LandlordId, l.Landlord?.DisplayName ?? "", l.Title, l.City, l.District, l.Address,
        l.Price, l.Rooms, l.AreaM2, l.AreaM2 > 0 ? Math.Round(l.Price / l.AreaM2, 2) : 0, l.Description,
        l.Floor, l.TotalFloors, l.BuildYear, l.EnergyClass,
        l.Latitude, l.Longitude, l.CreatedAt, l.ExpiresAt,
        l.Images.OrderBy(i => i.SortOrder).ThenBy(i => i.Id).Select(i => new ImageDto(i.Id, "/uploads/" + i.FileName)).ToList(), l.IsRented);

    private IQueryable<Listing> Base() => db.Listings.AsNoTracking().Include(l => l.Images).Include(l => l.Landlord);

    public async Task<PagedResult<ListingDto>> SearchAsync(ListingFilter f)
    {
        var now = DateTime.UtcNow;
        // expired listings are hidden immediately, the worker later soft-deletes them
        var q = Base().Where(l => l.ExpiresAt > now && !l.IsRented);
        if (f.MinPrice is { } min) q = q.Where(l => l.Price >= min);
        if (f.MaxPrice is { } max) q = q.Where(l => l.Price <= max);
        if (f.Rooms is { } rooms) q = q.Where(l => l.Rooms == rooms);
        if (!string.IsNullOrWhiteSpace(f.District)) q = q.Where(l => l.District == f.District);
        if (!string.IsNullOrWhiteSpace(f.City)) q = q.Where(l => l.City == f.City);
        if (f.MinArea is { } minA) q = q.Where(l => l.AreaM2 >= minA);
        if (f.MaxArea is { } maxA) q = q.Where(l => l.AreaM2 <= maxA);
        if (!string.IsNullOrWhiteSpace(f.Q))
        {
            var t = f.Q.Trim();
            q = q.Where(l => l.Title.Contains(t) || l.Address.Contains(t) || l.District.Contains(t) || l.City.Contains(t));
        }
        if (f.CreatedAfter is { } after) q = q.Where(l => l.CreatedAt > after.ToUniversalTime());

        var page = Math.Max(1, f.Page);
        var size = Math.Clamp(f.PageSize, 1, 500);
        var total = await q.CountAsync();
        var ordered = f.Sort switch
        {
            "priceAsc" => q.OrderBy(l => l.Price).ThenByDescending(l => l.Id),
            "priceDesc" => q.OrderByDescending(l => l.Price).ThenByDescending(l => l.Id),
            "areaDesc" => q.OrderByDescending(l => l.AreaM2).ThenByDescending(l => l.Id),
            "ppm2Asc" => q.OrderBy(l => l.Price / l.AreaM2).ThenByDescending(l => l.Id),
            _ => q.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id),
        };
        var items = await ordered
            .Skip((page - 1) * size).Take(size).AsSplitQuery().ToListAsync();
        return new PagedResult<ListingDto>(items.Select(ToDto).ToList(), total, page, size);
    }

    public async Task<ListingDto> GetAsync(int id)
    {
        var l = await Base().FirstOrDefaultAsync(x => x.Id == id) ?? throw new NotFoundException("Listing not found");
        return ToDto(l);
    }

    public async Task<List<ListingDto>> ForLandlordAsync(Guid landlordId) =>
        (await Base().Where(l => l.LandlordId == landlordId).OrderByDescending(l => l.CreatedAt).ToListAsync())
        .Select(ToDto).ToList();

    public async Task<ListingDto> CreateAsync(Guid landlordId, ListingRequest r)
    {
        var l = new Listing
        {
            LandlordId = landlordId,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(r.DaysActive ?? 30),
        };
        Apply(l, r);
        db.Listings.Add(l);
        await db.SaveChangesAsync();
        return await GetAsync(l.Id);
    }

    public async Task<ListingDto> UpdateAsync(int id, Guid userId, bool isAdmin, ListingRequest r)
    {
        var l = await db.Listings.FirstOrDefaultAsync(x => x.Id == id) ?? throw new NotFoundException("Listing not found");
        if (l.LandlordId != userId && !isAdmin) throw new ForbiddenException("Not your listing");
        Apply(l, r);
        if (r.DaysActive is { } d) l.ExpiresAt = DateTime.UtcNow.AddDays(d);
        await db.SaveChangesAsync();
        return await GetAsync(id);
    }

    public async Task DeleteAsync(int id, Guid userId, bool isAdmin)
    {
        var l = await db.Listings.FirstOrDefaultAsync(x => x.Id == id) ?? throw new NotFoundException("Listing not found");
        if (l.LandlordId != userId && !isAdmin) throw new ForbiddenException("Not your listing");
        l.IsDeleted = true;
        l.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    public async Task<int> ExpireAsync()
    {
        var now = DateTime.UtcNow;
        return await db.Listings.Where(l => l.ExpiresAt <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.IsDeleted, true).SetProperty(l => l.DeletedAt, now));
    }

    public Task<List<string>> DistrictsAsync() =>
        db.Listings.AsNoTracking().Select(l => l.District).Distinct().OrderBy(d => d).ToListAsync();

    private static void Apply(Listing l, ListingRequest r)
    {
        l.Title = r.Title.Trim();
        l.City = r.City.Trim();
        l.District = r.District.Trim();
        l.Address = r.Address.Trim();
        l.Price = r.Price;
        l.Rooms = r.Rooms;
        l.AreaM2 = r.AreaM2;
        l.Description = r.Description.Trim();
        l.Floor = r.Floor;
        l.TotalFloors = r.TotalFloors;
        l.BuildYear = r.BuildYear;
        l.EnergyClass = string.IsNullOrWhiteSpace(r.EnergyClass) ? null : r.EnergyClass;
        l.Latitude = r.Latitude;
        l.Longitude = r.Longitude;
    }
}
