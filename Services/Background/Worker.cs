using Microsoft.Extensions.Options;

namespace RentalPortal.Api.Background;

public class WorkerOptions
{
    public string ApiBaseUrl { get; set; } = "http://localhost:5080";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public int IntervalMinutes { get; set; } = 60;
    public bool Enabled { get; set; } = true;
}

/// <summary>Only triggers the job on a timer. All business logic lives in the API.</summary>
public class Worker(MaintenanceJob job, IOptions<WorkerOptions> opts, IHostApplicationLifetime lifetime, ILogger<Worker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!opts.Value.Enabled) { log.LogInformation("Worker disabled (Worker:Enabled=false)"); return; }

        // The job calls the API over HTTP, so wait until Kestrel is actually listening
        var started = new TaskCompletionSource();
        using (lifetime.ApplicationStarted.Register(() => started.TrySetResult()))
            await Task.WhenAny(started.Task, Task.Delay(Timeout.Infinite, ct)).ConfigureAwait(false);
        if (ct.IsCancellationRequested) return;

        var interval = TimeSpan.FromMinutes(Math.Max(1, opts.Value.IntervalMinutes));
        log.LogInformation("Worker started, interval {Interval}", interval);

        await RunSafely(ct); // run once at startup, then every interval
        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(ct)) await RunSafely(ct);
        }
        catch (OperationCanceledException) { }
    }

    private async Task RunSafely(CancellationToken ct)
    {
        try { await job.RunAsync(ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex) { log.LogError(ex, "Run failed, will retry on next tick"); }
    }
}
