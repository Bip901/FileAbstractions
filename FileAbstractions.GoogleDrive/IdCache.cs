namespace FileAbstractions.GoogleDrive;

internal class IdCache : LRUCache<string, string>
{
    public IdCache(int capacity, double timeToLiveSeconds = double.PositiveInfinity)
        : base(capacity, timeToLiveSeconds) { }
}
