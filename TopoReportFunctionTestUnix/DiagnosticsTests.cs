using Topo.Model.Diagnostics;
using Topo.Model.Login;

namespace TopoReportFunctionTest
{
    // The Diagnostics page: what it says about a role, and what it must never give away
    [TestClass]
    public class DiagnosticsTests
    {
        private static Profile In(string unitId, string section, string[] groupRoles, params string[] unitRoles) => new Profile
        {
            member = new Member { id = "secret-member", name = "Secret Person" },
            group = new Group { id = "secret-group", name = "Secret Group", roles = groupRoles },
            unit = new Unit { id = unitId, name = "Secret Unit", section = section, roles = unitRoles }
        };

        private static string[] Values(DiagnosticsSection section, string label) => section.Rows.Single(r => r.Label == label).Values;

        [TestMethod]
        public void RolesAreInPlainWordsWithALineForEachUnit()
        {
            var group = new[] { "group-leader" };
            var section = DiagnosticsReport.RoleSection(
                new[] { In("secret-1", "scout", group, "unit-member", "unit-council"), In("secret-2", "cub", group, "unit-member") },
                new[] { new MemberUnit { id = "secret-1", section = "scout", duty = "adult_leader", unit_council = true }, new MemberUnit { id = "secret-2", section = "cub", duty = "adult_leader" } }, false);

            CollectionAssert.AreEqual(new[] { "Leader" }, Values(section, "Role"));
            CollectionAssert.AreEqual(new[] { "Leader" }, Values(section, "Menu Topo gives you"));
            CollectionAssert.AreEqual(new[] { "Yes" }, Values(section, "Group leader in Terrain"));
            CollectionAssert.AreEqual(new[] { "Group leader" }, Values(section, "Terrain group roles"));
            CollectionAssert.AreEqual(new[] { "Scouts: Adult leader, on the unit council", "Cubs: Adult leader" }, Values(section, "Terrain unit roles"));
            Assert.IsFalse(DiagnosticsReport.ToText(new[] { section }).Contains("secret", StringComparison.OrdinalIgnoreCase));
        }

        [TestMethod]
        public void TwoUnitsOfOneSectionAreToldApartAndARoleThatMayHoldAnIdIsNotSpeltOut()
        {
            var section = DiagnosticsReport.RoleSection(
                new[] { In("a", "scout", new[] { "support-leader-group-secret" }), In("b", "scout", new[] { "thing-4ce3a7c4" }, "unit-council") }, null, false);

            CollectionAssert.AreEqual(new[] { "Scouts: No role", "Scouts (2): On the unit council" }, Values(section, "Terrain unit roles"));
            CollectionAssert.AreEqual(new[] { "Group support leader", "Another role" }, Values(section, "Terrain group roles"));
            CollectionAssert.AreEqual(new[] { "No" }, Values(section, "Group leader in Terrain"));
            StringAssert.Contains(Values(section, "Why").Single(), "Terrain did not give your units");
        }

        [TestMethod]
        public void AYouthWithNoGroupRoles()
        {
            var section = DiagnosticsReport.RoleSection(new[] { In("a", "scout", new string[0], "unit-member") }, new[] { new MemberUnit { id = "a", section = "scout", duty = "member" } }, true);

            CollectionAssert.AreEqual(new[] { "Youth" }, Values(section, "Role"));
            CollectionAssert.AreEqual(new[] { "Youth" }, Values(section, "Menu Topo gives you"));
            CollectionAssert.AreEqual(new[] { "None" }, Values(section, "Terrain group roles"));
            CollectionAssert.AreEqual(new[] { "Scouts: Member" }, Values(section, "Terrain unit roles"));
        }

        [TestMethod]
        [DataRow("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36", "Chrome 143 on Windows")]
        [DataRow("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36 Edg/143.0.0.0", "Edge 143 on Windows")]
        [DataRow("Mozilla/5.0 (X11; Linux x86_64; rv:146.0) Gecko/20100101 Firefox/146.0", "Firefox 146 on Linux")]
        [DataRow("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1", "Safari 18 on iPhone")]
        [DataRow("", "Unknown browser")]
        public void TheBrowserIsNamed(string userAgent, string expected) => Assert.AreEqual(expected, DiagnosticsReport.BrowserText(userAgent));

        [TestMethod]
        public void TheTimeZoneShowsItsOffset()
        {
            Assert.AreEqual("Australia/Sydney (UTC+11)", DiagnosticsReport.TimeZoneText("Australia/Sydney", TimeSpan.FromHours(11)));
            Assert.AreEqual("Australia/Adelaide (UTC+10:30)", DiagnosticsReport.TimeZoneText("Australia/Adelaide", TimeSpan.FromMinutes(630)));
        }
    }
}
