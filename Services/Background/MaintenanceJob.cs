namespace RentalPortal.Api.Background;

public class MaintenanceJob(PortalApiClient api, ILogger<MaintenanceJob> log)
{
    public async Task RunAsync(CancellationToken ct)
    {
        // 1. soft-delete expired listings
        var expired = await api.ExpireListingsAsync(ct);
        log.LogInformation("Expired listings: {Count}", expired);

        // 2. all saved searches
        var searches = await api.GetSavedSearchesAsync(ct);
        log.LogInformation("Checking {Count} saved searches", searches.Count);

        // taken before querying: anything created later is picked up next run, nothing is skipped
        var runStart = DateTime.UtcNow;
        foreach (var s in searches)
        {
            try
            {
                // 3. new listings since the last notification
                var found = await api.GetNewListingsAsync(s, s.LastNotifiedAt, ct);
                if (found.Total == 0) continue;

                // 4. notify + move the watermark
                var first = found.Items[0];
                var msg = found.Total == 1
                    ? $"Uus kuulutus otsingule „{s.Name}”: {first.Title}, {first.Price:0} €"
                    : $"{found.Total} uut kuulutust otsingule „{s.Name}” (nt {first.Title}, {first.Price:0} €)";
                await api.CreateNotificationAsync(new NotificationRequest(s.UserId, msg, first.Id, s.Id), ct);
                await api.MarkNotifiedAsync(s.Id, runStart, ct);
                log.LogInformation("Notified user {User} about {Count} listings (search {Search})", s.UserId, found.Total, s.Id);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // one broken search must not stop the others; the watermark stays so it is retried next hour
                log.LogError(ex, "Saved search {Id} failed", s.Id);
            }
        }
    }
}
