using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RentalPortal.Api.Domain;

namespace RentalPortal.Api.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider sp, IConfiguration cfg)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();

        var roles = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var r in Roles.All)
            if (!await roles.RoleExistsAsync(r)) await roles.CreateAsync(new IdentityRole<Guid>(r));

        var users = sp.GetRequiredService<UserManager<AppUser>>();
        var section = cfg.GetSection("Seed");
        var admin = await EnsureUser(users, section["AdminEmail"], section["AdminPassword"], "Administrator", Roles.Admin);
        var svc = await EnsureUser(users, section["ServiceEmail"], section["ServicePassword"], "Background Worker", Roles.Service);

        if (!section.GetValue("DemoData", true)) return;
        var landlord = await EnsureUser(users, "landlord@portal.local", section["DemoPassword"], "Maria Landlord", Roles.Landlord);
        await EnsureUser(users, "seeker@portal.local", section["DemoPassword"], "Sven Seeker", Roles.Seeker);
        if (landlord is null || await db.Listings.IgnoreQueryFilters().AnyAsync()) return;
        if (await ImportApartmentsAsync(sp, db, landlord)) return; // real data from SeedData/apartments.json

        (string d, double lat, double lng, string street)[] spots =
        [
            ("Kesklinn", 59.4370, 24.7536, "Narva mnt"), ("Kristiine", 59.4264, 24.7261, "Endla"),
            ("Mustamäe", 59.4139, 24.6935, "Mustamäe tee"), ("Lasnamäe", 59.4366, 24.8278, "Mustakivi tee"),
            ("Põhja-Tallinn", 59.4491, 24.7311, "Kalaranna"), ("Pirita", 59.4690, 24.8300, "Merivälja tee"),
            ("Nõmme", 59.3880, 24.6700, "Jaama"), ("Haabersti", 59.4302, 24.6540, "Haabersti"),
        ];
        var rnd = new Random(42);
        var list = new List<Listing>();
        for (var i = 0; i < 24; i++)
        {
            var s = spots[i % spots.Length];
            var rooms = rnd.Next(1, 5);
            var area = rooms * 17 + rnd.Next(8, 25);
            var perM2 = s.d switch { "Kesklinn" => 14, "Pirita" => 13, "Põhja-Tallinn" => 12, "Kristiine" => 11, "Nõmme" => 10, "Haabersti" => 10, "Mustamäe" => 9, _ => 8.5 };
            list.Add(new Listing
            {
                LandlordId = landlord.Id,
                Title = $"{rooms}-toaline korter, {s.d}",
                City = "Tallinn", District = s.d, Address = $"{s.street} {rnd.Next(1, 80)}-{rnd.Next(1, 40)}",
                Rooms = rooms, AreaM2 = area, Price = Math.Round((decimal)(area * perM2 + rnd.Next(-30, 30)), 0),
                TotalFloors = rnd.Next(3, 10), Floor = null, BuildYear = rnd.Next(1960, 2024), EnergyClass = new[] { "A", "B", "C", "D", "E" }[rnd.Next(5)],
                Description = "Valgusküllane korter, lähedal ühistransport ja kauplused. Mööbel olemas.",
                Latitude = s.lat + (rnd.NextDouble() - 0.5) * 0.01, Longitude = s.lng + (rnd.NextDouble() - 0.5) * 0.015,
                CreatedAt = DateTime.UtcNow.AddHours(-rnd.Next(1, 200)), ExpiresAt = DateTime.UtcNow.AddDays(rnd.Next(10, 40)),
            });
        }
        foreach (var x in list) x.Floor = rnd.Next(1, (x.TotalFloors ?? 5) + 1);
        // demo pictures: generated SVG placeholders (no external assets needed)
        var uploads = Path.Combine(sp.GetRequiredService<IWebHostEnvironment>().WebRootPath ?? Path.Combine(AppContext.BaseDirectory, "wwwroot"), "uploads");
        Directory.CreateDirectory(uploads);
        string[] palettes = ["#6b5b95", "#4f8a8b", "#b56576", "#6d8b74", "#c08552", "#5c7aa5"];
        foreach (var x in list)
        {
            var n = rnd.Next(1, 4);
            for (var k = 0; k < n; k++)
            {
                var name = $"demo-{x.Rooms}-{rnd.Next(6)}-{k}.svg";
                var path = Path.Combine(uploads, name);
                if (!File.Exists(path))
                {
                    var c = palettes[(x.Rooms + k + rnd.Next(6)) % palettes.Length];
                    File.WriteAllText(path, $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 640 440'><rect width='640' height='440' fill='{c}'/><rect y='300' width='640' height='140' fill='rgba(0,0,0,.18)'/><g fill='rgba(255,255,255,.9)'><rect x='170' y='150' width='300' height='170'/><polygon points='150,155 320,60 490,155'/></g><g fill='{c}'><rect x='215' y='190' width='60' height='60'/><rect x='365' y='190' width='60' height='60'/><rect x='295' y='240' width='50' height='80'/></g></svg>");
                }
                x.Images.Add(new ListingImage { FileName = name, OriginalName = name, SortOrder = k });
            }
        }
        db.Listings.AddRange(list);
        await db.SaveChangesAsync();
    }

    // District, street, coordinates for the 20 imported apartments (cheapest -> most expensive).
    private static readonly (string District, string Street, double Lat, double Lng)[] Places =
    [
        ("Lasnamäe", "Mustakivi tee 12", 59.4366, 24.8278), ("Mustamäe", "Mustamäe tee 33", 59.4139, 24.6935),
        ("Lasnamäe", "Pallasti 54", 59.4330, 24.8100), ("Mustamäe", "Ehitajate tee 41", 59.4010, 24.6700),
        ("Haabersti", "Haabersti 8", 59.4302, 24.6540), ("Nõmme", "Jaama 21", 59.3880, 24.6700),
        ("Kristiine", "Endla 15", 59.4264, 24.7261), ("Põhja-Tallinn", "Telliskivi 60", 59.4400, 24.7360),
        ("Kristiine", "Tehnika 7", 59.4240, 24.7200), ("Haabersti", "Õismäe tee 90", 59.4180, 24.6480),
        ("Põhja-Tallinn", "Kalaranna 18", 59.4491, 24.7311), ("Kesklinn", "Tartu mnt 52", 59.4290, 24.7640),
        ("Kesklinn", "Pikk 24", 59.4395, 24.7480), ("Kesklinn", "Rävala pst 8", 59.4350, 24.7510),
        ("Põhja-Tallinn", "Noblessneri 5", 59.4520, 24.7200), ("Kesklinn", "Estonia pst 10", 59.4340, 24.7490),
        ("Pirita", "Merivälja tee 30", 59.4690, 24.8300), ("Kesklinn", "Roosikrantsi 2", 59.4300, 24.7390),
        ("Pirita", "Rannamõisa tee 4", 59.4710, 24.8450), ("Kesklinn", "Harju 1", 59.4372, 24.7452),
    ];

    private sealed record ApartmentRow(int Id, string Tier, string Title, decimal Area_m2, string Rooms, decimal Price_rub, string Image, string Description);

    /// <summary>
    /// Imports SeedData/apartments.json (sale prices in RUB) as rental listings in EUR.
    /// Rent per m² is derived from the original price per m²: 11 €/m² (cheapest) .. 25 €/m² (most expensive), concave curve.
    /// </summary>
    private static async Task<bool> ImportApartmentsAsync(IServiceProvider sp, AppDbContext db, AppUser landlord)
    {
        var env = sp.GetRequiredService<IWebHostEnvironment>();
        var dir = Path.Combine(env.ContentRootPath, "SeedData");
        var file = Path.Combine(dir, "apartments.json");
        if (!File.Exists(file)) return false;

        var rows = System.Text.Json.JsonSerializer.Deserialize<List<ApartmentRow>>(await File.ReadAllTextAsync(file),
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower });
        if (rows is not { Count: > 0 }) return false;

        var uploads = Path.Combine(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), "uploads");
        Directory.CreateDirectory(uploads);
        var perM2 = rows.Select(r => r.Price_rub / r.Area_m2).ToList();
        decimal lo = perM2.Min(), hi = perM2.Max();
        var rnd = new Random(7);
        var created = new List<Listing>();

        foreach (var (r, i) in rows.Select((r, i) => (r, i)))
        {
            var place = Places[i % Places.Length];
            var t = (double)((perM2[i] - lo) / (hi - lo));
            var rate = 11 + 14 * Math.Sqrt(t);
            var rooms = new string(r.Rooms.TakeWhile(char.IsDigit).ToArray());
            var l = new Listing
            {
                LandlordId = landlord.Id,
                Title = r.Title,
                Description = r.Description,
                City = "Tallinn", District = place.District, Address = place.Street,
                AreaM2 = r.Area_m2,
                Rooms = rooms.Length > 0 ? int.Parse(rooms) : 1,   // "Комната"/"Студия" -> 1
                Price = Math.Round((decimal)rate * r.Area_m2 / 5) * 5,
                TotalFloors = 5 + i % 9, Floor = 1 + (i * 3) % (5 + i % 9),
                BuildYear = 1960 + i * 3, EnergyClass = "FEDCCBBBAAAAAAAAAAAA"[i].ToString(),
                Latitude = place.Lat + (rnd.NextDouble() - .5) * .004, Longitude = place.Lng + (rnd.NextDouble() - .5) * .006,
                CreatedAt = DateTime.UtcNow.AddHours(-(rows.Count - i) * 7), ExpiresAt = DateTime.UtcNow.AddDays(60),
            };
            var src = Path.Combine(dir, "images", r.Image);
            if (File.Exists(src))
            {
                var name = "seed-" + r.Image;
                File.Copy(src, Path.Combine(uploads, name), overwrite: true);
                l.Images.Add(new ListingImage { FileName = name, OriginalName = r.Image, SortOrder = 0 });
            }
            created.Add(l);
        }

        // Make sure every filter combination (district x 1..5 rooms) has at least one listing:
        // clone a real apartment with the same room count, re-priced for the district.
        var factor = new Dictionary<string, decimal>
        {
            ["Lasnamäe"] = .80m, ["Mustamäe"] = .85m, ["Haabersti"] = .90m, ["Nõmme"] = .95m,
            ["Põhja-Tallinn"] = 1.0m, ["Kristiine"] = 1.0m, ["Pirita"] = 1.10m, ["Kesklinn"] = 1.15m,
        };
        var order = factor.OrderBy(f => f.Value).Select(f => f.Key).ToList();
        for (var r = 1; r <= 5; r++)
        {
            var templates = created.Where(c => c.Rooms == r).OrderBy(c => c.Price).ToList();
            if (templates.Count == 0) continue;
            foreach (var d in order)
            {
                if (created.Any(c => c.Rooms == r && c.District == d)) continue;
                var t = templates[(int)Math.Round(order.IndexOf(d) / (double)(order.Count - 1) * (templates.Count - 1))];
                var spot = Places.First(pl => pl.District == d);
                var area = Math.Round(t.AreaM2 * (decimal)(0.94 + rnd.NextDouble() * 0.12));
                var rate = t.Price / t.AreaM2 / factor[t.District] * factor[d];
                var n = created.Count;
                var copy = new Listing
                {
                    LandlordId = landlord.Id, Title = $"{t.Title} — {d}", Description = t.Description,
                    City = "Tallinn", District = d, Address = Regex.Replace(spot.Street, @"\d+$", (3 + rnd.Next(60)).ToString()),
                    AreaM2 = area, Rooms = r, Price = Math.Round(rate * area / 5) * 5,
                    TotalFloors = 5 + n % 9, Floor = 1 + (n * 3) % (5 + n % 9), BuildYear = 1960 + (n * 3) % 62,
                    EnergyClass = "ABCDE"[n % 5].ToString(),
                    Latitude = spot.Lat + (rnd.NextDouble() - .5) * .006, Longitude = spot.Lng + (rnd.NextDouble() - .5) * .008,
                    CreatedAt = DateTime.UtcNow.AddHours(-rnd.Next(2, 120)), ExpiresAt = DateTime.UtcNow.AddDays(60),
                };
                foreach (var img in t.Images)
                    copy.Images.Add(new ListingImage { FileName = img.FileName, OriginalName = img.OriginalName, SortOrder = 0 });
                created.Add(copy);
            }
        }

        db.Listings.AddRange(created);
        await db.SaveChangesAsync();
        return true;
    }

    private static async Task<AppUser?> EnsureUser(UserManager<AppUser> users, string? email, string? password, string name, string role)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return null;
        var u = await users.FindByEmailAsync(email);
        if (u is null)
        {
            u = new AppUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = name };
            var res = await users.CreateAsync(u, password);
            if (!res.Succeeded) throw new InvalidOperationException("Seed user failed: " + string.Join(", ", res.Errors.Select(e => e.Description)));
        }
        if (!await users.IsInRoleAsync(u, role)) await users.AddToRoleAsync(u, role);
        return u;
    }
}
