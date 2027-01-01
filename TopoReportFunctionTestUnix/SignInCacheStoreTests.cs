using Topo.Model.Cache;

namespace TopoReportFunctionTest
{
    [TestClass]
    public class SignInCacheStoreTests
    {
        private static CacheEntry Entry(string key, long fetchedAt = 1, bool keep = false) => new CacheEntry { Key = key, Json = "\"x\"", FetchedAt = fetchedAt, Keep = keep };

        [TestMethod]
        public async Task ReadsReachTheBrowserOnlyForSomeoneRemembered()
        {
            var browser = new MemoryCacheStore();
            var remembered = false;
            var store = new SignInCacheStore(browser, () => remembered);

            await store.PutAsync(Entry("tab"));
            Assert.IsNotNull(await store.GetAsync("tab"));
            Assert.IsEmpty(await browser.KeysAsync());

            remembered = true;
            await store.PutAsync(Entry("kept"));
            Assert.IsNotNull(await browser.GetAsync("kept"));
            Assert.IsNull(await store.GetAsync("tab"));
        }

        [TestMethod]
        public async Task ClearingEmptiesTheBrowserWhoeverIsSignedIn()
        {
            var browser = new MemoryCacheStore();
            await browser.PutAsync(Entry("left by someone else"));
            var store = new SignInCacheStore(browser, () => false);
            await store.PutAsync(Entry("tab"));

            await store.ClearAsync();

            Assert.IsEmpty(await browser.KeysAsync());
            Assert.IsEmpty(await store.KeysAsync());
        }

        [TestMethod]
        public async Task OldReadsAreDroppedFromMemoryUnlessTheyAreToBeKept()
        {
            var store = new MemoryCacheStore();
            await store.PutAsync(Entry("old", 1));
            await store.PutAsync(Entry("old but kept", 1, true));
            await store.PutAsync(Entry("new", 9));

            await store.RemoveFetchedBeforeAsync(5);

            CollectionAssert.AreEquivalent(new[] { "old but kept", "new" }, (await store.KeysAsync()).ToList());
        }
    }
}
