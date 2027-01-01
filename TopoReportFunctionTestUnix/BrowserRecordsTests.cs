using Topo.Model.Login;

namespace TopoReportFunctionTest
{
    [TestClass]
    public class BrowserRecordsTests
    {
        [TestMethod]
        [DataRow("TopoAwardScan:g", true)]
        [DataRow("TopoYosScan:g", true)]
        [DataRow("TopoAutoAwards:g", false)]
        [DataRow("TopoYearsOfService:g", false)]
        [DataRow("SectionReportRoster_u", false)]
        public void OnlyTheAwardChecksFindingsAreWorkedOut(string key, bool workedOut)
        {
            Assert.AreEqual(workedOut, BrowserRecords.IsWorkedOut(key));
        }
    }
}
