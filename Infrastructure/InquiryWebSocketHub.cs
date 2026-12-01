using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using RentalPortal.Api.Dtos;
using RentalPortal.Api.Services;

namespace RentalPortal.Api.Infrastructure;

/// <summary>
/// Keeps open sockets grouped by "landlord-{userId}" and delivers InquiryReceived messages.
/// Registered as singleton; implements the notifier used by the services layer.
/// </summary>
public class InquiryWebSocketHub(ILogger<InquiryWebSocketHub> log) : IInquiryNotifier
{
    private sealed class Conn(WebSocket socket)
    {
        public WebSocket Socket { get; } = socket;
        public SemaphoreSlim SendLock { get; } = new(1, 1);
    }

    private readonly ConcurrentDictionary<string, ConcurrentDictionary<Guid, Conn>> _groups = new();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string GroupFor(Guid landlordId) => $"landlord-{landlordId}";

    /// <summary>Runs for the lifetime of the socket.</summary>
    public async Task HandleAsync(Guid landlordId, WebSocket socket, CancellationToken ct)
    {
        var group = GroupFor(landlordId);
        var id = Guid.NewGuid();
        var conn = new Conn(socket);
        _groups.GetOrAdd(group, _ => new()).TryAdd(id, conn);
        log.LogInformation("WS connected {Group} ({Id})", group, id);
        try
        {
            await SendAsync(conn, new { type = "Connected", group }, ct);
            var buf = new byte[1024];
            while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                var res = await socket.ReceiveAsync(buf, ct); // we only read to detect close/ping
                if (res.MessageType == WebSocketMessageType.Close) break;
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        finally
        {
            if (_groups.TryGetValue(group, out var g)) g.TryRemove(id, out _);
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                try { await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None); } catch { }
            }
            log.LogInformation("WS disconnected {Group} ({Id})", group, id);
        }
    }

    public async Task InquiryReceivedAsync(Guid landlordId, InquiryDto inquiry)
    {
        if (!_groups.TryGetValue(GroupFor(landlordId), out var group)) return;
        var msg = new { type = "InquiryReceived", data = inquiry };
        foreach (var (id, conn) in group.ToArray())
        {
            try { await SendAsync(conn, msg, CancellationToken.None); }
            catch (Exception ex)
            {
                log.LogWarning(ex, "WS send failed, dropping connection {Id}", id);
                group.TryRemove(id, out _);
            }
        }
    }

    private static async Task SendAsync(Conn c, object payload, CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, Json));
        await c.SendLock.WaitAsync(ct);
        try
        {
            if (c.Socket.State == WebSocketState.Open)
                await c.Socket.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
        }
        finally { c.SendLock.Release(); }
    }
}
