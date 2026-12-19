using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace FileAbstractions.GoogleDrive;

internal class LRUCache<TKey, TValue>
    where TKey : notnull
{
    public class Entry
    {
        public readonly TKey key;
        public readonly TValue value;

        public bool IsExpired => expiresAtTicks <= Stopwatch.GetTimestamp();

        private readonly long expiresAtTicks;

        internal Entry(TKey key, TValue value, long expiresAtTicks)
        {
            this.key = key;
            this.value = value;
            this.expiresAtTicks = expiresAtTicks;
        }
    }

    public int Count => entries.Count;

    public int Capacity { get; }

    private readonly long timeToLiveTicks;
    private readonly LinkedList<Entry> entries;
    private readonly Dictionary<TKey, LinkedListNode<Entry>> keyToEntry;

    /// <summary>
    /// Creates a new <see cref="LRUCache{TKey, TValue}"/>.
    /// </summary>
    /// <param name="capacity">The maximum amount of entries to hold at once before removing old entries.</param>
    /// <param name="timeToLiveSeconds">Optionally, how many seconds each entry will be valid for, or <c>double.PositiveInfinity</c> for infinite validity.</param>
    public LRUCache(int capacity, double timeToLiveSeconds = double.PositiveInfinity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity, nameof(capacity));
        Capacity = capacity;
        timeToLiveTicks = TtlSecondsToTicks(timeToLiveSeconds);
        entries = [];
        keyToEntry = [];
    }

    /// <summary>
    /// Adds or updates the cache entry corresponding to <paramref name="key"/> and marks it as most recently used.
    /// If <see cref="Capacity"/> will be exceeded by this addition, the least recently used entry will be removed before adding.
    /// </summary>
    /// <param name="key">The key of the entry to insert.</param>
    /// <param name="value">The cached data.</param>
    /// <param name="startTimestamp">The <see cref="Stopwatch.GetTimestamp()"/> when the entry was obtained, or 0 to set it to the current time.</param>
    public void Set(TKey key, TValue value, long startTimestamp = 0)
    {
        if (!Remove(key) && entries.Count >= Capacity)
        {
            // Remove least-recently-used cache entry
            keyToEntry.Remove(entries.Last!.Value.key);
            entries.RemoveLast();
        }
        if (startTimestamp == 0)
        {
            startTimestamp = Stopwatch.GetTimestamp();
        }
        long expiresAt =
            startTimestamp > long.MaxValue - timeToLiveTicks ? long.MaxValue : (startTimestamp + timeToLiveTicks);
        Entry entry = new Entry(key, value, expiresAt);
        keyToEntry[key] = entries.AddFirst(entry);
    }

    private static long TtlSecondsToTicks(double ttlSeconds)
    {
        if (double.IsPositiveInfinity(ttlSeconds))
        {
            return long.MaxValue;
        }
        ArgumentOutOfRangeException.ThrowIfNegative(ttlSeconds, nameof(ttlSeconds));

        double timeToLiveTicks = ttlSeconds * Stopwatch.Frequency;
        if (timeToLiveTicks >= long.MaxValue)
        {
            return long.MaxValue;
        }
        return (long)timeToLiveTicks;
    }

    /// <summary>
    /// Removes the cache entry corresponding to <paramref name="key"/>.
    /// </summary>
    /// <returns>Whether an entry was found and removed, regardless of expiry.</returns>
    public bool Remove(TKey key)
    {
        if (!keyToEntry.Remove(key, out LinkedListNode<Entry>? entryNode))
        {
            return false;
        }
        entries.Remove(entryNode);
        return true;
    }

    /// <summary>
    /// Returns the cache entry corresponding to <paramref name="key"/>, if it's not expired, and marks it as most recently used.
    /// </summary>
    /// <param name="key">The key to look for.</param>
    /// <param name="entry">The found entry.</param>
    /// <returns>Whether a matching entry was found.</returns>
    public bool TryGetValue(TKey key, [NotNullWhen(true)] out Entry? entry)
    {
        if (!keyToEntry.TryGetValue(key, out LinkedListNode<Entry>? entryNode))
        {
            entry = null;
            return false;
        }
        if (entryNode.Value.IsExpired)
        {
            Remove(key);
            entry = null;
            return false;
        }
        entry = entryNode.Value;

        // Mark entry as most-recently-used
        entries.Remove(entryNode);
        entries.AddFirst(entryNode);

        return true;
    }
}
