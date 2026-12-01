using System.ComponentModel.DataAnnotations;

namespace RentalPortal.Api.Dtos;

// ---------- auth ----------
public class RegisterRequest
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, MinLength(6)] public string Password { get; set; } = "";
    [Required, MaxLength(100)] public string DisplayName { get; set; } = "";
    /// <summary>Landlord or Seeker. Admin/Service accounts cannot be self-registered.</summary>
    [Required] public string Role { get; set; } = "Seeker";
}

public class LoginRequest
{
    [Required] public string Email { get; set; } = "";
    [Required] public string Password { get; set; } = "";
}

public record AuthResponse(string Token, DateTime ExpiresAt, Guid UserId, string Email, string DisplayName, string[] Roles);

// ---------- listings ----------
public class ListingFilter
{
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public int? Rooms { get; set; }
    public string? District { get; set; }
    public DateTime? CreatedAfter { get; set; }
    public string? City { get; set; }
    public decimal? MinArea { get; set; }
    public decimal? MaxArea { get; set; }
    /// <summary>Free text: matches title, address, district or city.</summary>
    public string? Q { get; set; }
    /// <summary>new (default) | priceAsc | priceDesc | areaDesc | ppm2Asc</summary>
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class ListingRequest
{
    [Required, MaxLength(150)] public string Title { get; set; } = "";
    [Required, MaxLength(80)] public string City { get; set; } = "Tallinn";
    [Required, MaxLength(80)] public string District { get; set; } = "";
    [Required, MaxLength(200)] public string Address { get; set; } = "";
    [Range(typeof(decimal), "1", "100000")] public decimal Price { get; set; }
    [Range(1, 20)] public int Rooms { get; set; }
    [Range(typeof(decimal), "5", "2000")] public decimal AreaM2 { get; set; }
    [MaxLength(4000)] public string Description { get; set; } = "";
    [Range(-2, 100)] public int? Floor { get; set; }
    [Range(1, 100)] public int? TotalFloors { get; set; }
    [Range(1800, 2100)] public int? BuildYear { get; set; }
    [RegularExpression("^(A|B|C|D|E|F|G|H)?$")] public string? EnergyClass { get; set; }
    [Range(-90d, 90d)] public double? Latitude { get; set; }
    [Range(-180d, 180d)] public double? Longitude { get; set; }
    /// <summary>How many days the listing stays active (from now). Defaults to 30 on create; on update it renews if set.</summary>
    [Range(1, 180)] public int? DaysActive { get; set; }
}

public record ImageDto(int Id, string Url);

public record ListingDto(
    int Id, Guid LandlordId, string LandlordName, string Title, string City, string District, string Address,
    decimal Price, int Rooms, decimal AreaM2, decimal PricePerM2, string Description,
    int? Floor, int? TotalFloors, int? BuildYear, string? EnergyClass,
    double? Latitude, double? Longitude, DateTime CreatedAt, DateTime ExpiresAt, List<ImageDto> Images, bool IsRented = false);

public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize);

public record ExpireResult(int Expired);

// ---------- inquiries ----------
public class InquiryRequest
{
    [Required, MaxLength(2000)] public string Message { get; set; } = "";
    [MaxLength(40)] public string ContactPhone { get; set; } = "";
}

public record InquiryDto(int Id, int ListingId, string ListingTitle, Guid SeekerId, string SeekerName,
    string SeekerEmail, string Message, string ContactPhone, DateTime CreatedAt);

// ---------- saved searches ----------
public class SavedSearchRequest
{
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    [Range(typeof(decimal), "0", "100000")] public decimal? MinPrice { get; set; }
    [Range(typeof(decimal), "0", "100000")] public decimal? MaxPrice { get; set; }
    [Range(1, 20)] public int? Rooms { get; set; }
    [MaxLength(80)] public string? District { get; set; }
}

public record SavedSearchDto(int Id, Guid UserId, string Name, decimal? MinPrice, decimal? MaxPrice,
    int? Rooms, string? District, DateTime CreatedAt, DateTime LastNotifiedAt);

public class NotifiedRequest
{
    [Required] public DateTime LastNotifiedAt { get; set; }
}

// ---------- notifications ----------
public class NotificationRequest
{
    [Required] public Guid UserId { get; set; }
    [Required, MaxLength(500)] public string Message { get; set; } = "";
    public int? ListingId { get; set; }
    public int? SavedSearchId { get; set; }
}

public record NotificationDto(int Id, Guid UserId, int? ListingId, int? SavedSearchId, string Message, bool IsRead, DateTime CreatedAt);

// ---------- stats ----------
public record DistrictStatDto(string City, string District, decimal AvgPricePerM2, decimal AvgPrice, int Count);

public class RentRequest
{
    /// <summary>Move-in date (today or later).</summary>
    public DateOnly StartDate { get; set; }
    [Range(1, 12)] public int Months { get; set; } = 1;
    [StringLength(100)] public string? CardHolder { get; set; }
    [StringLength(25)] public string? CardNumber { get; set; }
    [StringLength(7)] public string? Expiry { get; set; }
    [StringLength(4)] public string? Cvc { get; set; }
}

public record QuoteDto(int ListingId, string ListingTitle, decimal MonthlyRent, int Months, decimal Subtotal,
    decimal DiscountPercent, decimal DiscountAmount, decimal Total, bool IsFirstRental);

public record PaymentDto(
    int Id, string ReceiptNumber, int? ListingId, string ListingTitle, string ListingAddress,
    string LandlordName, DateOnly StartDate, DateOnly EndDate, int Months, decimal MonthlyRent,
    decimal DiscountAmount, decimal Amount, bool IsFirstRental, string Method, string Status, DateTime CreatedAt,
    string TenantName, string TenantEmail);

public record RevenueDto(int Rentals, decimal Total, decimal Discounts);
