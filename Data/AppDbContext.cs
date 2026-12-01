using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RentalPortal.Api.Domain;

namespace RentalPortal.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<ListingImage> ListingImages => Set<ListingImage>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<Inquiry> Inquiries => Set<Inquiry>();
    public DbSet<SavedSearch> SavedSearches => Set<SavedSearch>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        // SQL Server returns DateTime with Kind=Unspecified; mark everything as UTC so JSON gets a trailing 'Z'
        // SQLite has no native decimal: store money/area as REAL so ORDER BY / AVG work in SQL
        c.Properties<decimal>().HaveConversion<double>();
        c.Properties<decimal?>().HaveConversion<double>();
        c.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        c.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<AppUser>().Property(u => u.DisplayName).HasMaxLength(100);

        b.Entity<Listing>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(150);
            e.Property(x => x.City).HasMaxLength(80);
            e.Property(x => x.District).HasMaxLength(80);
            e.Property(x => x.Address).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.EnergyClass).HasMaxLength(3);
            e.Property(x => x.Price);
            e.Property(x => x.AreaM2);
            e.HasOne(x => x.Landlord).WithMany().HasForeignKey(x => x.LandlordId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.District, x.Price });
            e.HasIndex(x => x.CreatedAt);
            // soft delete: expired / removed listings are invisible by default
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        b.Entity<ListingImage>(e =>
        {
            e.HasOne(x => x.Listing).WithMany(l => l.Images).HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.FileName).HasMaxLength(100);
            e.Property(x => x.OriginalName).HasMaxLength(255);
        });

        b.Entity<Favorite>(e =>
        {
            e.HasKey(x => new { x.UserId, x.ListingId });
            e.HasOne(x => x.Listing).WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Inquiry>(e =>
        {
            e.Property(x => x.Message).HasMaxLength(2000);
            e.Property(x => x.ContactPhone).HasMaxLength(40);
            e.HasOne(x => x.Listing).WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Seeker).WithMany().HasForeignKey(x => x.SeekerId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<SavedSearch>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.District).HasMaxLength(80);
            e.Property(x => x.MinPrice);
            e.Property(x => x.MaxPrice);
            e.HasIndex(x => x.UserId);
        });

        b.Entity<Payment>(e =>
        {
            e.Property(x => x.ListingTitle).HasMaxLength(150);
            e.Property(x => x.ListingAddress).HasMaxLength(200);
            e.Property(x => x.LandlordName).HasMaxLength(100);
            e.Property(x => x.Method).HasMaxLength(60);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Ignore(x => x.ReceiptNumber);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.LandlordId);
        });

        b.Entity<Notification>(e =>
        {
            e.Property(x => x.Message).HasMaxLength(500);
            e.HasIndex(x => new { x.UserId, x.IsRead });
        });
    }
}

public class UtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
    v => v.ToUniversalTime(), v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

public class NullableUtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime?, DateTime?>(
    v => v.HasValue ? v.Value.ToUniversalTime() : v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
