using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.Options;

namespace RentalPortal.Api.Background;

public record AuthResponse(string Token, DateTime ExpiresAt);
public record ExpireResult(int Expired);
public record SavedSearchDto(int Id, Guid UserId, string Name, decimal? MinPrice, decimal? MaxPrice, int? Rooms, string? District, DateTime LastNotifiedAt);
public record ListingDto(int Id, string Title, string District, decimal Price, int Rooms, DateTime CreatedAt);
public record PagedResult<T>(List<T> Items, int Total);
public record NotificationRequest(Guid UserId, string Message, int? ListingId, int? SavedSearchId);

/// <summary>Typed HttpClient for the portal API. Logs in with the Service account and refreshes the token as needed.</summary>
public class PortalApiClient(HttpClient http, IOptions<WorkerOptions> opts)
{
    private string? _token;
    private DateTime _expires = DateTime.MinValue;

    private async Task EnsureLoginAsync(CancellationToken ct)
    {
        if (_token is not null && DateTime.UtcNow < _expires.AddMinutes(-2)) return;
        var res = await http.PostAsJsonAsync("api/auth/login", new { opts.Value.Email, opts.Value.Password }, ct);
        res.EnsureSuccessStatusCode();
        var auth = (await res.Content.ReadFromJsonAsync<AuthResponse>(ct))!;
        _token = auth.Token;
        _expires = auth.ExpiresAt.ToUniversalTime();
    }

    private async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> make, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            await EnsureLoginAsync(ct);
            using var req = make();
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
            var res = await http.SendAsync(req, ct);
            if (res.StatusCode == HttpStatusCode.Unauthorized && attempt == 0) { _token = null; res.Dispose(); continue; }
            res.EnsureSuccessStatusCode();
            return res;
        }
    }

    private async Task<T> GetAsync<T>(string url, CancellationToken ct)
    {
        using var res = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, url), ct);
        return (await res.Content.ReadFromJsonAsync<T>(ct))!;
    }

    public async Task<int> ExpireListingsAsync(CancellationToken ct)
    {
        using var res = await SendAsync(() => new HttpRequestMessage(HttpMethod.Post, "api/listings/expire"), ct);
        return (await res.Content.ReadFromJsonAsync<ExpireResult>(ct))!.Expired;
    }

    public Task<List<SavedSearchDto>> GetSavedSearchesAsync(CancellationToken ct) =>
        GetAsync<List<SavedSearchDto>>("api/saved-searches", ct);

    public Task<PagedResult<ListingDto>> GetNewListingsAsync(SavedSearchDto s, DateTime createdAfter, CancellationToken ct)
    {
        var q = new StringBuilder("api/listings?pageSize=50");
        if (s.MinPrice is { } min) q.Append("&minPrice=").Append(min.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (s.MaxPrice is { } max) q.Append("&maxPrice=").Append(max.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (s.Rooms is { } rooms) q.Append("&rooms=").Append(rooms);
        if (!string.IsNullOrWhiteSpace(s.District)) q.Append("&district=").Append(Uri.EscapeDataString(s.District));
        q.Append("&createdAfter=").Append(Uri.EscapeDataString(createdAfter.ToUniversalTime().ToString("o")));
        return GetAsync<PagedResult<ListingDto>>(q.ToString(), ct);
    }

    public async Task CreateNotificationAsync(NotificationRequest n, CancellationToken ct)
    {
        using var res = await SendAsync(() => new HttpRequestMessage(HttpMethod.Post, "api/notifications") { Content = JsonContent.Create(n) }, ct);
    }

    public async Task MarkNotifiedAsync(int searchId, DateTime at, CancellationToken ct)
    {
        using var res = await SendAsync(() => new HttpRequestMessage(HttpMethod.Patch, $"api/saved-searches/{searchId}/notified")
            { Content = JsonContent.Create(new { lastNotifiedAt = at }) }, ct);
    }
}
