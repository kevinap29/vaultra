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
    IAsyncEnumerable<SseEventMessage> SubscribeAsync(CancellationToken ct);
    Task StreamToResponseAsync(HttpContext context, CancellationToken ct);
}

public sealed class SseEventHub : ISseEventBroadcaster
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentDictionary<Guid, Channel<SseEventMessage>> _subscribers = new();
    private long _sequence;

    public int SubscriberCount => _subscribers.Count;

    public void Publish(string eventName, object payload)
    {
        var id = Interlocked.Increment(ref _sequence);
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var message = new SseEventMessage(id, eventName, json);

        foreach (var kv in _subscribers)
        {
            if (!kv.Value.Writer.TryWrite(message) && kv.Value.Reader.Completion.IsCompleted)
            {
                _subscribers.TryRemove(kv.Key, out _);
            }
        }
    }

    public IAsyncEnumerable<SseEventMessage> SubscribeAsync(CancellationToken ct)
    {
        var subscriberId = Guid.NewGuid();
        var channel = Channel.CreateBounded<SseEventMessage>(new BoundedChannelOptions(128)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        _subscribers[subscriberId] = channel;
        var registration = ct.Register(() =>
        {
            _subscribers.TryRemove(subscriberId, out _);
            channel.Writer.TryComplete();
        });

        return ReadSubscriptionAsync(subscriberId, channel, registration, ct);
    }

    /// <summary>
    /// Streams Server-Sent Events to an HTTP response with <see cref="SemaphoreSlim"/>-serialized writes,
    /// periodic keepalives, and eager subscriber cleanup on disconnect.
    /// </summary>
    public async Task StreamToResponseAsync(HttpContext context, CancellationToken ct)
    {
        context.Response.Headers["Content-Type"] = "text/event-stream; charset=utf-8";
        context.Response.Headers["Cache-Control"] = "no-cache, no-store";
        context.Response.Headers["X-Accel-Buffering"] = "no";

        using var writeLock = new SemaphoreSlim(1, 1);
        using var streamCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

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

        var subscription = SubscribeAsync(streamCts.Token);
        Task? keepaliveTask = null;

        try
        {
            if (!await TryWriteSseAsync("retry: 3000\nevent: connected\ndata: {\"status\":\"connected\"}\n\n", streamCts.Token).ConfigureAwait(false))
            {
                return;
            }

            keepaliveTask = Task.Run(async () =>
            {
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
                try
                {
                    while (await timer.WaitForNextTickAsync(streamCts.Token).ConfigureAwait(false))
                    {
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

            await foreach (var evt in subscription.ConfigureAwait(false))
            {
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
        }
    }

    private async IAsyncEnumerable<SseEventMessage> ReadSubscriptionAsync(
        Guid subscriberId,
        Channel<SseEventMessage> channel,
        CancellationTokenRegistration registration,
        [EnumeratorCancellation] CancellationToken ct)
    {
        try
        {
            await foreach (var item in channel.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                yield return item;
            }
        }
        finally
        {
            registration.Dispose();
            _subscribers.TryRemove(subscriberId, out _);
            channel.Writer.TryComplete();
        }
    }
}
