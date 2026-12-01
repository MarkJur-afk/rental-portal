using Microsoft.AspNetCore.Identity;

namespace RentalPortal.Api.Domain;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Landlord = "Landlord";
    public const string Seeker = "Seeker";
    public const string Service = "Service";
    public static readonly string[] All = [Admin, Landlord, Seeker, Service];
    /// <summary>Roles a user may pick when registering publicly.</summary>
    public static readonly string[] Registerable = [Landlord, Seeker];
}

public class AppUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Listing
{
    public int Id { get; set; }
    public Guid LandlordId { get; set; }
    public AppUser? Landlord { get; set; }
    public string Title { get; set; } = "";
    public string City { get; set; } = "";
    public string District { get; set; } = "";
    public string Address { get; set; } = "";
    public decimal Price { get; set; }
    public int Rooms { get; set; }
    public decimal AreaM2 { get; set; }
    public string Description { get; set; } = "";
    public int? Floor { get; set; }
    public int? TotalFloors { get; set; }
    public int? BuildYear { get; set; }
    public string? EnergyClass { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    /// <summary>Set when a seeker has paid the rent: the listing leaves the search results.</summary>
    public bool IsRented { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public List<ListingImage> Images { get; set; } = [];
}

public class ListingImage
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    public Listing? Listing { get; set; }
    public string FileName { get; set; } = "";
    public string OriginalName { get; set; } = "";
    public int SortOrder { get; set; }
}

public class Favorite
{
    public Guid UserId { get; set; }
    public int ListingId { get; set; }
    public Listing? Listing { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Inquiry
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    public Listing? Listing { get; set; }
    public Guid SeekerId { get; set; }
    public AppUser? Seeker { get; set; }
    public string Message { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class SavedSearch
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public string Name { get; set; } = "";
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public int? Rooms { get; set; }
    public string? District { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastNotifiedAt { get; set; } = DateTime.UtcNow;
}

public class Notification
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public int? ListingId { get; set; }
    public int? SavedSearchId { get; set; }
    public string Message { get; set; } = "";
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public static class PaymentStatus
{
    public const string Paid = "Paid";
}

/// <summary>A seeker rents an apartment: one payment = one receipt. Card number is never stored, only the last 4 digits.</summary>
public class Payment
{
    public int Id { get; set; }
    /// <summary>The tenant (Seeker) who paid.</summary>
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }
    public int? ListingId { get; set; }
    public string ListingTitle { get; set; } = "";
    public string ListingAddress { get; set; } = "";
    public Guid LandlordId { get; set; }
    public string LandlordName { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public int Months { get; set; }
    public decimal MonthlyRent { get; set; }
    /// <summary>Welcome discount for a new user's first rental (0 for regular users).</summary>
    public decimal DiscountAmount { get; set; }
    /// <summary>Total charged.</summary>
    public decimal Amount { get; set; }
    public bool IsFirstRental { get; set; }
    public string Method { get; set; } = "";
    public string Status { get; set; } = PaymentStatus.Paid;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string ReceiptNumber => $"RC-{CreatedAt:yyyy}-{Id:D6}";
}
