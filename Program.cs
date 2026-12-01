using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using RentalPortal.Api.Background;
using RentalPortal.Api.Data;
using RentalPortal.Api.Domain;
using RentalPortal.Api.Infrastructure;
using RentalPortal.Api.Services;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

// SQLite file database: created and migrated by code on startup (no server / container needed)
var sqlite = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(cfg.GetConnectionString("Default") ?? "Data Source=rentalportal.db");
if (!Path.IsPathRooted(sqlite.DataSource))
    sqlite.DataSource = Path.Combine(builder.Environment.ContentRootPath, sqlite.DataSource);
Directory.CreateDirectory(Path.GetDirectoryName(sqlite.DataSource)!);
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(sqlite.ConnectionString)
    .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));

builder.Services.AddIdentity<AppUser, IdentityRole<Guid>>(o =>
    {
        o.Password.RequiredLength = 6;
        o.Password.RequireNonAlphanumeric = false;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 8;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/Denied";
});

builder.Services.Configure<JwtOptions>(cfg.GetSection("Jwt"));
var jwt = cfg.GetSection("Jwt").Get<JwtOptions>()!;
if (jwt.Key.Length < 32) throw new InvalidOperationException("Jwt:Key must be at least 32 characters");

builder.Services.AddAuthentication()
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true, ValidIssuer = jwt.Issuer,
            ValidateAudience = true, ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = System.Security.Claims.ClaimTypes.Name,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
        };
        o.Events = new JwtBearerEvents
        {
            // Browsers cannot set headers on a WebSocket: the token comes as ?access_token= (only for /ws paths)
            OnMessageReceived = ctx =>
            {
                var token = ctx.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) && ctx.HttpContext.Request.Path.StartsWithSegments("/ws"))
                    ctx.Token = token;
                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IListingService, ListingService>();
builder.Services.AddScoped<IImageService, ImageService>();
builder.Services.AddScoped<IFavoriteService, FavoriteService>();
builder.Services.AddScoped<IInquiryService, InquiryService>();
builder.Services.AddScoped<ISavedSearchService, SavedSearchService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IStatsService, StatsService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
// Background worker (formerly a separate project): talks to the API over HTTP only, no DbContext
builder.Services.Configure<WorkerOptions>(cfg.GetSection("Worker"));
builder.Services.AddHttpClient<PortalApiClient>((sp, c) =>
{
    var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<WorkerOptions>>().Value;
    c.BaseAddress = new Uri(o.ApiBaseUrl);
    c.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddSingleton<MaintenanceJob>();
builder.Services.AddHostedService<Worker>();
builder.Services.AddSingleton<InquiryWebSocketHub>();
builder.Services.AddSingleton<IInquiryNotifier>(sp => sp.GetRequiredService<InquiryWebSocketHub>());

builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.ReferenceHandler = null);
builder.Services.AddRazorPages();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo { Title = "Üürikorterite portaal API", Version = "v1" });
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
        Description = "Paste the token from POST /api/auth/login",
    });
    o.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", doc)] = [],
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    await DbSeeder.SeedAsync(scope.ServiceProvider, cfg);

if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Error");
// Числа в формах всегда с точкой, независимо от локали ОС (иначе "59.43" не парсится на ru/et).
var invariant = new System.Globalization.CultureInfo("");
app.UseRequestLocalization(new Microsoft.AspNetCore.Builder.RequestLocalizationOptions
{
    DefaultRequestCulture = new Microsoft.AspNetCore.Localization.RequestCulture(invariant),
    SupportedCultures = [invariant],
    SupportedUICultures = [invariant],
    RequestCultureProviders = []
});
app.UseMiddleware<AppExceptionMiddleware>();
app.UseMiddleware<TranslationMiddleware>();
app.UseStaticFiles();
app.UseSwagger();
app.UseSwaggerUI();
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// /ws/inquiries?access_token=<JWT>  — only landlords; group = landlord-{userId}
app.MapGet("/ws/inquiries", async (HttpContext ctx, InquiryWebSocketHub hub) =>
{
    if (!ctx.WebSockets.IsWebSocketRequest) return Results.BadRequest("WebSocket request expected");
    using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
    await hub.HandleAsync(ctx.User.GetUserId(), ws, ctx.RequestAborted);
    return Results.Empty;
}).RequireAuthorization(new AuthorizeAttribute
{
    AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = Roles.Landlord,
});

// language switch: /lang/{et|ru|en}?returnUrl=/path
app.MapGet("/lang/{code}", (string code, string? returnUrl, HttpContext ctx) =>
{
    if (Localizer.Supported.Contains(code))
        ctx.Response.Cookies.Append(Localizer.Cookie, code, new CookieOptions
        { Expires = DateTimeOffset.UtcNow.AddYears(1), SameSite = SameSiteMode.Lax, IsEssential = true, HttpOnly = true });
    return Results.LocalRedirect(!string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//") ? returnUrl : "/");
});

app.MapControllers();
app.MapRazorPages();
app.Run();

public partial class Program;
