using Topo.Model.Common;
using Topo.Model.Members;
using Topo.Model.Program;

namespace TopoReportFunctionTest
{
    [TestClass]
    public class FailedReadTests
    {
        [TestMethod]
        [DataRow("{\"results\":[]}", true)]
        [DataRow("{\"message\":\"Internal server error\"}", false)]
        [DataRow("", false)]
        public void AnErrorIsNotAnEmptyList(string body, bool expected) => Assert.AreEqual(expected, TerrainReadException.IsList(body));

        [TestMethod]
        public void OnlyAForbiddenReadIsRefused()
        {
            Assert.IsTrue(new TerrainReadException("the members", 403).Refused);
            Assert.IsFalse(new TerrainReadException("the members", 500).Refused);
            Assert.IsFalse(new TerrainReadException("the members", 0).Refused);
            Assert.AreEqual("Couldn't read the members from Terrain.", new TerrainReadException("the members", 0).Message);
        }

        [TestMethod]
        [DataRow("Ben Sample", "Ben", "Sample")]
        [DataRow("Ben Van Sample", "Ben", "Van Sample")]
        [DataRow("Ben van der Sample", "Ben", "van der Sample")]
        [DataRow("Ben  Sample ", "Ben", "Sample")]
        [DataRow("Ben", "Ben", "")]
        [DataRow(null, "", "")]
        public void ASurnameKeepsItsSpaces(string? name, string first, string last) => Assert.AreEqual((first, last), ProfileName.Split(name));
    }

    [TestClass]
    public class ReportUnitTests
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
