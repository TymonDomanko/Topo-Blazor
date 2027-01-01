using Topo.Model.Program;

namespace TopoReportFunctionTest
{
    [TestClass]
    public class ProgramReportUnitTests
    {
        private static readonly Dictionary<string, string> Units = new() { ["u1"] = "Scout Unit", ["u2"] = "Venturer Unit" };
        private static readonly Dictionary<string, string> Sections = new() { ["u1"] = "scout", ["u2"] = "venturer" };
        private static readonly Dictionary<string, string> Calendars = new() { ["g"] = "Test Group", ["u1"] = "Scout Unit", ["old"] = "venturer unit ", ["x"] = "Cub Unit" };

        private static (string, string) For(string? unit, params string[] calendars) => ReportUnit.For(unit, Units, Sections, Calendars, calendars, "Test Group");

        [TestMethod]
        public void TheChosenUnitComesFirst() => Assert.AreEqual(("Venturer Unit", "venturer"), For("u2", "u1"));

        [TestMethod]
        public void WithNoUnitOneCalendarGivesItsUnit()
        {
            Assert.AreEqual(("Scout Unit", "scout"), For("", "u1"));
            Assert.AreEqual(("Venturer Unit", "venturer"), For(null, "old"));
        }

        [TestMethod]
        public void ACalendarThatIsNotAUnitOfTheirsGoesByItsName() => Assert.AreEqual(("Cub Unit", ""), For("", "x"));

        [TestMethod]
        public void SeveralCalendarsGoUnderTheGroup() => Assert.AreEqual(("Test Group", ""), For("", "u1", "g"));
    }
}
