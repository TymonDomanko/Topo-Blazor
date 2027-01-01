using Newtonsoft.Json;
using Topo.Model.Cache;
using Topo.Model.Login;
using Topo.Model.ReportGeneration;

namespace TopoReportFunctionTest
{
    // What may be left behind in a browser, or in the report function's log
    [TestClass]
    public class SignedOutTests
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

        [TestMethod]
        [DataRow("TopoAwardScan:g", true, false)]
        [DataRow("TopoYosScan:g", true, false)]
        [DataRow("SectionReportRoster_u", false, true)]
        [DataRow("ProgramBuilder_u", false, true)]
        [DataRow("u_ApprovalsList", false, true)]
        [DataRow("u_MemberGenders", false, true)]
        [DataRow("ProgramBuilder_LastUnit", false, false)]
        // what Topo still has to take a leader off must never be lost
        [DataRow("ProgramBuilder_UnitCouncil", false, false)]
        [DataRow("TopoDefaults", false, false)]
        [DataRow("TopoAutoAwards:g", false, false)]
        public void WhatIsAboutPeopleIsKnownByItsKey(string key, bool workedOut, bool savedWork)
        {
            Assert.AreEqual(workedOut, BrowserRecords.IsWorkedOut(key));
            Assert.AreEqual(savedWork, BrowserRecords.IsSavedWork(key));
        }

        [TestMethod]
        public void SavedWorkIsListedInWords()
        {
            var found = BrowserRecords.Describe(new[] { "SectionReportRoster_a", "ProgramBuilder_a", "ProgramBuilder_b", "ProgramBuilder_LastUnit", "u_MemberGenders" });

            CollectionAssert.AreEqual(new[] { "1 section report roster", "2 programs from Program Builder" }, found);
            Assert.IsEmpty(BrowserRecords.Describe(new[] { "TopoDefaults", "u_MemberGenders" }));
        }

        [TestMethod]
        [DoNotParallelize]
        [DataRow("[{\"first_name\":\"Zebedee\"}]")]
        // a report that fails: the error's message quotes what could not be read
        [DataRow("[{\"isAdultLeader\":\"Zebedee\"}]")]
        public void TheReportFunctionLogsNothingAboutMembers(string members)
        {
            SetEnvironment.SetSyncfusionLicense();
            var request = new ReportGenerationRequest { ReportType = ReportType.MemberList, OutputType = OutputType.Excel, GroupName = "Zebedee's group", Section = "scout", UnitName = "Unit", ReportData = members };
            var log = new StringWriter();
            var console = Console.Out;
            Console.SetOut(log);
            try
            {
                new TopoReportFunction.Function().FunctionHandler(new Amazon.Lambda.APIGatewayEvents.APIGatewayProxyRequest { Body = JsonConvert.SerializeObject(request) }, null!);
            }
            finally
            {
                Console.SetOut(console);
            }

            StringAssert.Contains(log.ToString(), "Report: MemberList as Excel");
            Assert.IsFalse(log.ToString().Contains("Zebedee"));
        }
    }
}
