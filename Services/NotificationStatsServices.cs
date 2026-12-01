using Microsoft.EntityFrameworkCore;
using RentalPortal.Api.Data;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;

namespace RentalPortal.Api.Services;

public interface INotificationService
{
    Task<NotificationDto> CreateAsync(NotificationRequest r);
    Task<List<NotificationDto>> ListAsync(Guid userId);
    Task<int> UnreadCountAsync(Guid userId);
    Task MarkAllReadAsync(Guid userId);
}

public class NotificationService(AppDbContext db) : INotificationService
{
    public async Task<NotificationDto> CreateAsync(NotificationRequest r)
    {
        if (!await db.Users.AnyAsync(u => u.Id == r.UserId)) throw new NotFoundException("User not found");
        var n = new Notification { UserId = r.UserId, Message = r.Message, ListingId = r.ListingId, SavedSearchId = r.SavedSearchId };
        db.Notifications.Add(n);
        await db.SaveChangesAsync();
        return new NotificationDto(n.Id, n.UserId, n.ListingId, n.SavedSearchId, n.Message, n.IsRead, n.CreatedAt);
    }

    public Task<List<NotificationDto>> ListAsync(Guid userId) =>
        db.Notifications.AsNoTracking().Where(n => n.UserId == userId).OrderByDescending(n => n.CreatedAt).Take(100)
            .Select(n => new NotificationDto(n.Id, n.UserId, n.ListingId, n.SavedSearchId, n.Message, n.IsRead, n.CreatedAt))
            .ToListAsync();

    public Task<int> UnreadCountAsync(Guid userId) => db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead);

    public Task MarkAllReadAsync(Guid userId) =>
        db.Notifications.Where(n => n.UserId == userId && !n.IsRead).ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
}

public interface IStatsService
{
    Task<List<DistrictStatDto>> PricePerM2ByDistrictAsync();
}

public class StatsService(AppDbContext db) : IStatsService
{
    public async Task<List<DistrictStatDto>> PricePerM2ByDistrictAsync()
    {
        var now = DateTime.UtcNow;
        var rows = await db.Listings.AsNoTracking().Where(l => l.ExpiresAt > now && !l.IsRented && l.AreaM2 > 0)
            .GroupBy(l => new { l.City, l.District })
            .Select(g => new
            {
                g.Key.City, g.Key.District,
                PerM2 = g.Average(l => l.Price / l.AreaM2),
                Price = g.Average(l => l.Price),
                Count = g.Count(),
            }).ToListAsync();
        return rows.OrderBy(r => r.PerM2)
            .Select(r => new DistrictStatDto(r.City, r.District, Math.Round(r.PerM2, 2), Math.Round(r.Price, 2), r.Count))
            .ToList();
    }
}
