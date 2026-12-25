using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http;

namespace VaultraMcp.Core.Infrastructure.Events;

public sealed record SseEventMessage(long Id, string EventName, string DataJson);

public interface ISseEventBroadcaster
{
    void Publish(string eventName, object payload);
    void DisconnectSession(string sessionId);
    IAsyncEnumerable<SseEventMessage> SubscribeAsync(CancellationToken ct);
    Task StreamToResponseAsync(HttpContext context, CancellationToken ct);
    Task StreamToResponseAsync(
        HttpContext context,
        string? sessionId,
        DateTime? expiresUtc,
        Func<CancellationToken, Task<bool>>? verifySessionActiveAsync,
        CancellationToken ct);
}

public sealed class SseEventHub : ISseEventBroadcaster
{
    public const int MaxTotalSubscribers = 32;
    public const int MaxSubscribersPerSession = 8;

    private const int SessionReverifyTickModulo = 4;
    private const string TooManyStreamsJson =
        """{"error":"too_many_streams","message":"Maximum concurrent event streams reached."}""";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly Lock _capacityLock = new();
    private readonly ConcurrentDictionary<Guid, SseSubscriber> _subscribers = new();
    private readonly TimeSpan _keepaliveInterval;
    private long _sequence;

    public SseEventHub()
        : this(TimeSpan.FromSeconds(15))
    {
    }

    internal SseEventHub(TimeSpan keepaliveInterval)
    {
        _keepaliveInterval = keepaliveInterval > TimeSpan.Zero ? keepaliveInterval : TimeSpan.FromSeconds(15);
    }

    private sealed record SseSubscriber(
        Guid ConnectionId,
        string? SessionId,
        DateTime? ExpiresUtc,
        CancellationTokenSource DisconnectCts,
        Channel<SseEventMessage> Channel);

    public int SubscriberCount => _subscribers.Count;

    public void Publish(string eventName, object payload)
    {
        var id = Interlocked.Increment(ref _sequence);
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var message = new SseEventMessage(id, eventName, json);

        foreach (var kv in _subscribers)
        {
            if (!kv.Value.Channel.Writer.TryWrite(message) && kv.Value.Channel.Reader.Completion.IsCompleted)
            {
                _subscribers.TryRemove(kv.Key, out _);
            }
        }
    }

    public void DisconnectSession(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return;
        }

        foreach (var kv in _subscribers)
        {
            if (string.Equals(kv.Value.SessionId, sessionId, StringComparison.Ordinal) &&
                _subscribers.TryRemove(kv.Key, out var subscriber))
            {
                try
                {
                    subscriber.DisconnectCts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                }

                subscriber.Channel.Writer.TryComplete();
            }
        }
    }

    public IAsyncEnumerable<SseEventMessage> SubscribeAsync(CancellationToken ct)
    {
        if (!TryRegisterSubscriber(sessionId: null, expiresUtc: null, out var subscriber))
        {
            throw new InvalidOperationException("Maximum concurrent SSE subscribers reached.");
        }

        var registration = ct.Register(() => RemoveAndComplete(subscriber));
        return ReadSubscriptionAsync(subscriber, registration, ct);
    }

    public Task StreamToResponseAsync(HttpContext context, CancellationToken ct) =>
        StreamToResponseAsync(context, sessionId: null, expiresUtc: null, verifySessionActiveAsync: null, ct);

    /// <summary>
    /// Streams Server-Sent Events to an HTTP response with bounded concurrency caps,
    /// <see cref="SemaphoreSlim"/>-serialized writes, session revocation/expiry enforcement,
    /// periodic keepalives, and eager subscriber cleanup on disconnect.
    /// </summary>
    public async Task StreamToResponseAsync(
        HttpContext context,
        string? sessionId,
        DateTime? expiresUtc,
        Func<CancellationToken, Task<bool>>? verifySessionActiveAsync,
        CancellationToken ct)
    {
        if (expiresUtc.HasValue && DateTime.UtcNow >= expiresUtc.Value)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        // Enforce total & per-session concurrency limits BEFORE writing text/event-stream headers
        if (!TryRegisterSubscriber(sessionId, expiresUtc, out var subscriber))
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsync(TooManyStreamsJson, ct).ConfigureAwait(false);
            return;
        }

        context.Response.Headers["Content-Type"] = "text/event-stream; charset=utf-8";
        context.Response.Headers["Cache-Control"] = "no-cache, no-store";
        context.Response.Headers["X-Accel-Buffering"] = "no";

        using var writeLock = new SemaphoreSlim(1, 1);
        using var streamCts = CancellationTokenSource.CreateLinkedTokenSource(ct, subscriber.DisconnectCts.Token);

        async Task<bool> TryWriteSseAsync(string payload, CancellationToken token)
        {
            try
            {
                await writeLock.WaitAsync(token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
            {
                return false;
            }

            try
            {
                await context.Response.WriteAsync(payload, token).ConfigureAwait(false);
                await context.Response.Body.FlushAsync(token).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
            {
                return false;
            }
            finally
            {
                writeLock.Release();
            }
        }

        Task? keepaliveTask = null;

        try
        {
            if (!await TryWriteSseAsync("retry: 3000\nevent: connected\ndata: {\"status\":\"connected\"}\n\n", streamCts.Token).ConfigureAwait(false))
            {
                return;
            }

            keepaliveTask = Task.Run(async () =>
            {
                using var timer = new PeriodicTimer(_keepaliveInterval);
                var tickCount = 0;
                try
                {
                    while (await timer.WaitForNextTickAsync(streamCts.Token).ConfigureAwait(false))
                    {
                        if (expiresUtc.HasValue && DateTime.UtcNow >= expiresUtc.Value)
                        {
                            await streamCts.CancelAsync().ConfigureAwait(false);
                            break;
                        }

                        tickCount++;
                        if (verifySessionActiveAsync is not null && tickCount % SessionReverifyTickModulo == 0)
                        {
                            bool stillActive;
                            try
                            {
                                stillActive = await verifySessionActiveAsync(streamCts.Token).ConfigureAwait(false);
                            }
                            catch (Exception ex) when (ex is not OperationCanceledException)
                            {
                                stillActive = false;
                            }

                            if (!stillActive)
                            {
                                await streamCts.CancelAsync().ConfigureAwait(false);
                                break;
                            }
                        }

                        if (!await TryWriteSseAsync(": keepalive\n\n", streamCts.Token).ConfigureAwait(false))
                        {
                            await streamCts.CancelAsync().ConfigureAwait(false);
                            break;
                        }
                    }
                }
                catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
                {
                }
            }, CancellationToken.None);

            await foreach (var evt in subscriber.Channel.Reader.ReadAllAsync(streamCts.Token).ConfigureAwait(false))
            {
                if (expiresUtc.HasValue && DateTime.UtcNow >= expiresUtc.Value)
                {
                    break;
                }

                var frame = new StringBuilder()
                    .Append("id: ").Append(evt.Id).Append('\n')
                    .Append("event: ").Append(evt.EventName).Append('\n')
                    .Append("data: ").Append(evt.DataJson).Append("\n\n")
                    .ToString();

                if (!await TryWriteSseAsync(frame, streamCts.Token).ConfigureAwait(false))
                {
                    break;
                }
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
        {
        }
        finally
        {
            RemoveAndComplete(subscriber);
            await streamCts.CancelAsync().ConfigureAwait(false);
            if (keepaliveTask is not null)
            {
                try
                {
                    await keepaliveTask.ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
                {
                }
            }

            subscriber.DisconnectCts.Dispose();
        }
    }

    private bool TryRegisterSubscriber(string? sessionId, DateTime? expiresUtc, out SseSubscriber subscriber)
    {
        lock (_capacityLock)
        {
            if (_subscribers.Count >= MaxTotalSubscribers)
            {
                subscriber = null!;
                return false;
            }

            if (!string.IsNullOrWhiteSpace(sessionId))
            {
                var sessionCount = 0;
                foreach (var existing in _subscribers.Values)
                {
                    if (string.Equals(existing.SessionId, sessionId, StringComparison.Ordinal))
                    {
                        sessionCount++;
                        if (sessionCount >= MaxSubscribersPerSession)
                        {
                            subscriber = null!;
                            return false;
                        }
                    }
                }
            }

            var connectionId = Guid.NewGuid();
            var channel = Channel.CreateBounded<SseEventMessage>(new BoundedChannelOptions(128)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false
            });

            subscriber = new SseSubscriber(
                connectionId,
                string.IsNullOrWhiteSpace(sessionId) ? null : sessionId,
                expiresUtc,
                new CancellationTokenSource(),
                channel);

            _subscribers[connectionId] = subscriber;
            return true;
        }
    }

    private void RemoveAndComplete(SseSubscriber subscriber)
    {
        _subscribers.TryRemove(subscriber.ConnectionId, out _);
        try
        {
            subscriber.DisconnectCts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        subscriber.Channel.Writer.TryComplete();
    }

    private async IAsyncEnumerable<SseEventMessage> ReadSubscriptionAsync(
        SseSubscriber subscriber,
        CancellationTokenRegistration registration,
        [EnumeratorCancellation] CancellationToken ct)
    {
        try
        {
            await foreach (var item in subscriber.Channel.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                yield return item;
            }
        }
        finally
        {
            registration.Dispose();
            RemoveAndComplete(subscriber);
            subscriber.DisconnectCts.Dispose();
        }
    }
}
