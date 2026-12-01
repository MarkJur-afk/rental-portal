using Microsoft.EntityFrameworkCore;
using RentalPortal.Api.Data;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Infrastructure;

namespace RentalPortal.Api.Services;

public interface IImageService
{
    Task<List<ImageDto>> AddAsync(int listingId, Guid userId, bool isAdmin, IReadOnlyCollection<IFormFile> files);
    Task DeleteAsync(int listingId, int imageId, Guid userId, bool isAdmin);
}

public class ImageService(AppDbContext db, IWebHostEnvironment env) : IImageService
{
    private const int MaxImagesPerListing = 10;
    private const long MaxBytes = 5 * 1024 * 1024;
    private static readonly Dictionary<string, string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg", ["image/png"] = ".png", ["image/webp"] = ".webp",
    };

    private string UploadDir
    {
        get
        {
            var dir = Path.Combine(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), "uploads");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public async Task<List<ImageDto>> AddAsync(int listingId, Guid userId, bool isAdmin, IReadOnlyCollection<IFormFile> files)
    {
        var listing = await db.Listings.Include(l => l.Images).FirstOrDefaultAsync(l => l.Id == listingId)
                      ?? throw new NotFoundException("Listing not found");
        if (listing.LandlordId != userId && !isAdmin) throw new ForbiddenException("Not your listing");
        var valid = files.Where(f => f.Length > 0).ToList();
        if (valid.Count == 0) throw new AppException("No files uploaded");
        if (listing.Images.Count + valid.Count > MaxImagesPerListing)
            throw new AppException($"A listing can have at most {MaxImagesPerListing} images");

        foreach (var f in valid)
        {
            if (!Allowed.ContainsKey(f.ContentType)) throw new AppException($"'{f.FileName}': only JPEG, PNG or WebP allowed");
            if (f.Length > MaxBytes) throw new AppException($"'{f.FileName}': max size is 5 MB");
        }

        var added = new List<ListingImage>();
        var next = listing.Images.Count == 0 ? 0 : listing.Images.Max(i => i.SortOrder) + 1;
        foreach (var f in valid)
        {
            // file name is generated server-side; the client-supplied name is never used for the path
            var name = Guid.NewGuid().ToString("N") + Allowed[f.ContentType];
            await using (var fs = File.Create(Path.Combine(UploadDir, name)))
                await f.CopyToAsync(fs);
            var img = new ListingImage
            {
                ListingId = listingId, FileName = name, SortOrder = next++,
                OriginalName = Path.GetFileName(f.FileName)[..Math.Min(Path.GetFileName(f.FileName).Length, 255)],
            };
            listing.Images.Add(img);
            added.Add(img);
        }
        await db.SaveChangesAsync();
        return added.Select(i => new ImageDto(i.Id, "/uploads/" + i.FileName)).ToList();
    }

    public async Task DeleteAsync(int listingId, int imageId, Guid userId, bool isAdmin)
    {
        var img = await db.ListingImages.Include(i => i.Listing)
                      .FirstOrDefaultAsync(i => i.Id == imageId && i.ListingId == listingId)
                  ?? throw new NotFoundException("Image not found");
        if (img.Listing!.LandlordId != userId && !isAdmin) throw new ForbiddenException("Not your listing");
        db.ListingImages.Remove(img);
        await db.SaveChangesAsync();
        var path = Path.Combine(UploadDir, img.FileName);
        if (File.Exists(path)) File.Delete(path);
    }
}
