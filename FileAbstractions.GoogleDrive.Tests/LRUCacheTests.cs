using Xunit;

namespace FileAbstractions.GoogleDrive.Tests;

public class LRUCacheTests
{
    [Fact]
    public void InfiniteTtlEntriesDoNotExpire()
    {
        LRUCache<string, string> cache = new(2, timeToLiveSeconds: double.PositiveInfinity);
        cache.Set("a", "id-a");

        Assert.True(cache.TryGetValue("a", out LRUCache<string, string>.Entry? entry));
        Assert.Equal("id-a", entry.value);
        Assert.False(entry.IsExpired);
    }

    [Fact]
    public void ExpiredEntriesAreRemovedOnLookup()
    {
        LRUCache<string, string> cache = new(2, timeToLiveSeconds: 0);
        cache.Set("a", "id-a");

        Assert.False(cache.TryGetValue("a", out _));
        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void LeastRecentlyUsedEntryIsEvicted()
    {
        LRUCache<string, string> cache = new(2, timeToLiveSeconds: double.PositiveInfinity);
        cache.Set("a", "id-a");
        cache.Set("b", "id-b");
        Assert.True(cache.TryGetValue("a", out _));

        cache.Set("c", "id-c");

        Assert.Equal(2, cache.Count);
        Assert.False(cache.TryGetValue("b", out _));
        Assert.True(cache.TryGetValue("a", out LRUCache<string, string>.Entry? a));
        Assert.Equal("id-a", a.value);
        Assert.True(cache.TryGetValue("c", out _));
    }

    [Fact]
    public void SettingExistingKeyUpdatesValueWithoutExceedingCapacity()
    {
        LRUCache<string, string> cache = new(1, timeToLiveSeconds: double.PositiveInfinity);
        cache.Set("a", "old");
        cache.Set("a", "new");

        Assert.Equal(1, cache.Count);
        Assert.True(cache.TryGetValue("a", out LRUCache<string, string>.Entry? entry));
        Assert.Equal("new", entry.value);
    }

    [Fact]
    public void NonPositiveCapacityIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LRUCache<string, string>(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LRUCache<string, string>(-1));
    }
}
