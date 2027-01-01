namespace Topo.Model.Cache
{
    // Keeps entries only while the page is open: nothing is left in the browser once the tab is closed
    public class MemoryCacheStore : ICacheStore
    {
        private readonly Dictionary<string, CacheEntry> _entries = new Dictionary<string, CacheEntry>();

        public Task<CacheEntry?> GetAsync(string key) => Task.FromResult(_entries.GetValueOrDefault(key));

        public Task PutAsync(CacheEntry entry)
        {
            _entries[entry.Key] = entry;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<string>> KeysAsync() => Task.FromResult<IReadOnlyList<string>>(_entries.Keys.ToList());

        public Task RemoveAsync(IReadOnlyList<string> keys)
        {
            foreach (var key in keys)
            {
                _entries.Remove(key);
            }
            return Task.CompletedTask;
        }

        public Task ClearAsync()
        {
            _entries.Clear();
            return Task.CompletedTask;
        }

        public Task RemoveFetchedBeforeAsync(long fetchedAt) =>
            RemoveAsync(_entries.Values.Where(e => e.FetchedAt < fetchedAt && !e.Keep).Select(e => e.Key).ToList());
    }
}
