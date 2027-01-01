using Blazored.LocalStorage;

namespace Topo.Services
{
    // Where the background award checks keep what they found, which has Scouts' names in it: in the browser for someone who ticked
    // "Remember Me", and only while the tab is open for anyone else
    public class CheckResultsStore
    {
        private readonly ILocalStorageService _localStorage;
        private readonly StorageService _storageService;
        private readonly Dictionary<string, object> _tab = new Dictionary<string, object>();

        public CheckResultsStore(ILocalStorageService localStorage, StorageService storageService)
        {
            _localStorage = localStorage;
            _storageService = storageService;
        }

        public async Task<T?> GetAsync<T>(string key) where T : class
        {
            if (_storageService.IsRemembered)
            {
                return await _localStorage.GetItemAsync<T>(key);
            }
            return _tab.GetValueOrDefault(key) as T;
        }

        public async Task SetAsync<T>(string key, T value) where T : class
        {
            if (_storageService.IsRemembered)
            {
                await _localStorage.SetItemAsync(key, value);
            }
            else
            {
                _tab[key] = value;
            }
        }
    }
}
