using Topo.Model.Login;

namespace TopoReportFunctionTest
{
    [TestClass]
    public class BrowserRecordsTests
    {
        [TestMethod]
        [DataRow("SectionReportRoster_u", true)]
        [DataRow("u_ApprovalsList", true)]
        [DataRow("u_MemberGenders", true)]
        [DataRow("TopoDefaults", false)]
        public void WhatIsAboutPeopleIsKnownByItsKey(string key, bool savedWork)
        {
            Assert.AreEqual(savedWork, BrowserRecords.IsSavedWork(key));
        }

        [TestMethod]
        public void SavedWorkIsListedInWords()
        {
            var found = BrowserRecords.Describe(new[] { "SectionReportRoster_a", "SectionReportRoster_b", "u_ApprovalsList", "u_MemberGenders" });

            CollectionAssert.AreEqual(new[] { "2 section report rosters", "1 approvals list" }, found);
            Assert.IsEmpty(BrowserRecords.Describe(new[] { "TopoSession", "u_MemberGenders" }));
        }
    }
}
