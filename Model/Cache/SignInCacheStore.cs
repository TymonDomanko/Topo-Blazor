namespace Topo.Model.Cache
{
    // Keeps entries in the browser for someone who ticked "Remember Me", and only while the tab is open for anyone else, so closing it on a
    // shared computer leaves no young people's records behind
    public class SignInCacheStore : ICacheStore
    {
        private readonly ICacheStore _browser;
        private readonly ICacheStore _tab = new MemoryCacheStore();
        private readonly Func<bool> _isRemembered;

        public SignInCacheStore(ICacheStore browser, Func<bool> isRemembered)
        {
            _browser = browser;
            _isRemembered = isRemembered;
        }

        private ICacheStore Current => _isRemembered() ? _browser : _tab;

        public Task<CacheEntry?> GetAsync(string key) => Current.GetAsync(key);

        public Task PutAsync(CacheEntry entry) => Current.PutAsync(entry);

        public Task<IReadOnlyList<string>> KeysAsync() => Current.KeysAsync();

        public Task RemoveAsync(IReadOnlyList<string> keys) => Current.RemoveAsync(keys);

        // Both, whoever is signed in
        public async Task ClearAsync()
        {
            await _tab.ClearAsync();
            await _browser.ClearAsync();
        }

        public Task RemoveFetchedBeforeAsync(long fetchedAt) => Current.RemoveFetchedBeforeAsync(fetchedAt);
    }
}
