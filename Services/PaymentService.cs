using Microsoft.EntityFrameworkCore;
using RentalPortal.Api.Data;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;

namespace RentalPortal.Api.Services;

public interface IPaymentService
{
    /// <summary>Price for renting a listing for N months (a new user gets a welcome discount on the first rental).</summary>
    Task<QuoteDto> QuoteAsync(int listingId, Guid userId, int months);
    /// <summary>Seeker pays the rent: the listing becomes rented, the landlord is notified, a receipt is issued.</summary>
    Task<PaymentDto> RentAsync(int listingId, Guid userId, RentRequest r);
    /// <summary>Tenant: own payments. Landlord: payments for own listings. Admin: all.</summary>
    Task<List<PaymentDto>> ListAsync(Guid userId, bool isAdmin, bool isLandlord);
    Task<PaymentDto> GetAsync(int id, Guid userId, bool isAdmin);
    Task<RevenueDto> RevenueAsync();
}

/// <summary>
/// Demo payment provider: nothing is really charged. Test card 4242 4242 4242 4242 succeeds,
/// 4000 0000 0000 0002 is declined. The card number is never stored (only the last 4 digits).
/// </summary>
public class PaymentService(AppDbContext db, IConfiguration cfg) : IPaymentService
{
    private decimal WelcomeDiscount => cfg.GetValue("Pricing:FirstRentalDiscountPercent", 10m);

    private static PaymentDto ToDto(Payment p) => new(
        p.Id, p.ReceiptNumber, p.ListingId, p.ListingTitle, p.ListingAddress, p.LandlordName,
        p.StartDate, p.StartDate.AddMonths(p.Months), p.Months, p.MonthlyRent, p.DiscountAmount, p.Amount,
        p.IsFirstRental, p.Method, p.Status, p.CreatedAt, p.User?.DisplayName ?? "", p.User?.Email ?? "");

    private async Task<Listing> RentableAsync(int listingId, Guid userId)
    {
        var l = await db.Listings.Include(x => x.Landlord).FirstOrDefaultAsync(x => x.Id == listingId)
                ?? throw new NotFoundException("Listing not found");
        if (l.LandlordId == userId) throw new AppException("Oma korterit ei saa üürida.");
        if (l.IsRented) throw new AppException("See korter on juba üüritud.", 409);
        if (l.ExpiresAt <= DateTime.UtcNow) throw new AppException("Kuulutus on aegunud.", 410);
        return l;
    }

    public async Task<QuoteDto> QuoteAsync(int listingId, Guid userId, int months)
    {
        var l = await RentableAsync(listingId, userId);
        return await BuildQuote(l, userId, Math.Clamp(months, 1, 12));
    }

    private async Task<QuoteDto> BuildQuote(Listing l, Guid userId, int months)
    {
        var first = !await db.Payments.AnyAsync(p => p.UserId == userId);
        var sub = l.Price * months;
        var pct = first ? WelcomeDiscount : 0m;
        var disc = Math.Round(sub * pct / 100, 2);
        return new QuoteDto(l.Id, l.Title, l.Price, months, sub, pct, disc, sub - disc, first);
    }

    public async Task<PaymentDto> RentAsync(int listingId, Guid userId, RentRequest r)
    {
        var l = await RentableAsync(listingId, userId);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (r.StartDate < today || r.StartDate > today.AddYears(1))
            throw new AppException("Sissekolimise kuupäev peab olema täna või hiljem (kuni 1 aasta ette).");
        if (r.Months is < 1 or > 12) throw new AppException("Üüriperiood on 1–12 kuud.");

        var q = await BuildQuote(l, userId, r.Months);
        var last4 = ValidateCard(r);

        var p = new Payment
        {
            UserId = userId, ListingId = l.Id, ListingTitle = l.Title, ListingAddress = $"{l.Address}, {l.District}, {l.City}",
            LandlordId = l.LandlordId, LandlordName = l.Landlord?.DisplayName ?? "",
            StartDate = r.StartDate, Months = r.Months, MonthlyRent = l.Price,
            DiscountAmount = q.DiscountAmount, Amount = q.Total, IsFirstRental = q.IsFirstRental,
            Method = "Kaart ···· " + last4, Status = PaymentStatus.Paid, CreatedAt = DateTime.UtcNow,
        };
        l.IsRented = true;
        db.Payments.Add(p);
        var tenant = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
        db.Notifications.Add(new Notification
        {
            UserId = l.LandlordId, ListingId = l.Id,
            Message = $"Korter «{l.Title}» on üüritud ({tenant.DisplayName}, {r.Months} {(r.Months == 1 ? "kuu" : "kuud")} alates {r.StartDate:dd.MM.yyyy}). Laekus {q.Total:0.00} €.",
        });
        await db.SaveChangesAsync();
        return await GetAsync(p.Id, userId, false);
    }

    private static string ValidateCard(RentRequest c)
    {
        var num = new string((c.CardNumber ?? "").Where(char.IsDigit).ToArray());
        if (num.Length is < 13 or > 19 || !Luhn(num)) throw new AppException("Kaardi number on vigane.");
        var parts = (c.Expiry ?? "").Split('/', StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !int.TryParse(parts[0], out var mm) || !int.TryParse(parts[1], out var yy) || mm is < 1 or > 12)
            throw new AppException("Aegumiskuupäev peab olema kujul KK/AA.");
        if (yy < 100) yy += 2000;
        var now = DateTime.UtcNow;
        if (yy < now.Year || (yy == now.Year && mm < now.Month)) throw new AppException("Kaart on aegunud.");
        var cvc = c.Cvc ?? "";
        if (cvc.Length is < 3 or > 4 || !cvc.All(char.IsDigit)) throw new AppException("CVC on vigane.");
        if (string.IsNullOrWhiteSpace(c.CardHolder)) throw new AppException("Sisesta kaardiomaniku nimi.");
        if (num == "4000000000000002") throw new AppException("Makse lükati tagasi (kaardil pole piisavalt vahendeid).", 402);
        return num[^4..];
    }

    private static bool Luhn(string n)
    {
        int sum = 0; bool alt = false;
        for (int i = n.Length - 1; i >= 0; i--)
        {
            int d = n[i] - '0';
            if (alt) { d *= 2; if (d > 9) d -= 9; }
            sum += d; alt = !alt;
        }
        return sum % 10 == 0;
    }

    private IQueryable<Payment> Q() => db.Payments.AsNoTracking().Include(p => p.User);

    public async Task<List<PaymentDto>> ListAsync(Guid userId, bool isAdmin, bool isLandlord)
    {
        var q = Q();
        if (!isAdmin) q = isLandlord ? q.Where(p => p.LandlordId == userId) : q.Where(p => p.UserId == userId);
        return (await q.OrderByDescending(p => p.CreatedAt).ToListAsync()).Select(ToDto).ToList();
    }

    public async Task<PaymentDto> GetAsync(int id, Guid userId, bool isAdmin)
    {
        var p = await Q().FirstOrDefaultAsync(x => x.Id == id) ?? throw new NotFoundException("Receipt not found");
        if (p.UserId != userId && p.LandlordId != userId && !isAdmin) throw new ForbiddenException("Not your receipt");
        return ToDto(p);
    }

    public async Task<RevenueDto> RevenueAsync()
    {
        var rows = await db.Payments.AsNoTracking().Select(p => new { p.Amount, p.DiscountAmount }).ToListAsync();
        return new RevenueDto(rows.Count, rows.Sum(r => r.Amount), rows.Sum(r => r.DiscountAmount));
    }
}
