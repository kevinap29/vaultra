using System.Collections.Concurrent;

namespace VaultraMcp.Core.Infrastructure.Auth;

/// <summary>
/// Bounded per-IP sliding window rate limiter for auth failures and OAuth endpoints.
/// </summary>
public sealed class IpRateLimiter
{
    private const int MaxBuckets = 10_000;
    private readonly ConcurrentDictionary<string, Queue<DateTime>> _buckets = new(StringComparer.OrdinalIgnoreCase);

    public bool IsExceeded(string bucketKey, int maxEvents, TimeSpan window)
    {
        if (!_buckets.TryGetValue(bucketKey, out var queue))
        {
            return false;
        }

        var cutoff = DateTime.UtcNow - window;
        lock (queue)
        {
            Prune(queue, cutoff);
            return queue.Count >= maxEvents;
        }
    }

    public bool RecordAndCheckExceeded(string bucketKey, int maxEvents, TimeSpan window)
    {
        if (_buckets.Count >= MaxBuckets && !_buckets.ContainsKey(bucketKey))
        {
            PruneAllExpired(window);
            if (_buckets.Count >= MaxBuckets)
            {
                return true;
            }
        }

        var queue = _buckets.GetOrAdd(bucketKey, _ => new Queue<DateTime>());
        var now = DateTime.UtcNow;
        var cutoff = now - window;

        lock (queue)
        {
            Prune(queue, cutoff);
            queue.Enqueue(now);
            return queue.Count > maxEvents;
        }
    }

    public void Reset(string bucketKey) => _buckets.TryRemove(bucketKey, out _);

    private static void Prune(Queue<DateTime> queue, DateTime cutoff)
    {
        while (queue.Count > 0 && queue.Peek() < cutoff)
        {
            queue.Dequeue();
        }
    }

    private void PruneAllExpired(TimeSpan window)
    {
        var cutoff = DateTime.UtcNow - window;
        foreach (var kv in _buckets)
        {
            lock (kv.Value)
            {
                Prune(kv.Value, cutoff);
                if (kv.Value.Count == 0)
                {
                    _buckets.TryRemove(kv.Key, out _);
                }
            }
        }
    }
}
