using Topo.Model.Help;
using Topo.Model.Login;

namespace TopoReportFunctionTest
{
    [TestClass]
    public class HelpPagesTests
    {
        // The pages in each level's menu (NavMenuItems in the Topo project, which the tests can't reach), and the progress details page
        // that Personal Progress opens
        private static readonly string[] YouthMenu =
        {
            "", "sia", "siaprogress", "oas", "oasprogress", "milestone", "milestoneprogress", "awards", "logbook", "progress/progress",
            "progress/details/abc", "program", "programideas", "wallchart", "readytosubmit", "scoutinghistory/member", "settings", "diagnostics"
        };

        private static readonly string[] CouncilMenu = YouthMenu.Concat(new[]
        {
            "approvals/approvals", "approvals/pending", "approvals/massaward", "members", "patrolplanner", "programideas/proposed",
            "programbuilder", "signinsheet", "attendance", "sectionreport"
        }).ToArray();

        private static readonly string[] LeaderMenu = CouncilMenu.Concat(new[] { "scoutinghistory/unit", "badgeorder", "logging" }).ToArray();

        [TestMethod]
        public void APageLinksToItsOwnWikiPage()
        {
            Assert.AreEqual(HelpPages.WikiUrl + "/Members", HelpPages.UrlFor("members"));
            Assert.AreEqual(HelpPages.WikiUrl + "/Home-Page", HelpPages.UrlFor(""));
        }

        [TestMethod]
        public void AddressesAreReadLeniently()
        {
            Assert.AreEqual("Members", HelpPages.PageFor("/members"));
            Assert.AreEqual("Members", HelpPages.PageFor("Members/"));
            Assert.AreEqual("Members", HelpPages.PageFor("members?unit=1"));
            Assert.AreEqual("Wallchart", HelpPages.PageFor("wallchart#top"));
            Assert.AreEqual("Home-Page", HelpPages.PageFor(null));
        }

        [TestMethod]
        public void SubPagesEachHaveTheirOwnWikiPage()
        {
            var subPages = new[] { "approvals/approvals", "approvals/pending", "approvals/massaward", "scoutinghistory/member", "scoutinghistory/unit", "programideas", "programideas/proposed", "progress/progress" };
            var wikiPages = subPages.Select(p => HelpPages.PageFor(p)).ToList();
            Assert.IsFalse(wikiPages.Any(p => p == null), "every sub page has one");
            Assert.AreEqual(subPages.Length, wikiPages.Distinct().Count(), "and no two share one");
        }

        [TestMethod]
        public void ThePatrolPlannerIsFoundAtEitherAddress()
        {
            Assert.AreEqual("Patrol-Planner", HelpPages.PageFor("patrolplanner"));
            Assert.AreEqual("Patrol-Planner", HelpPages.PageFor("members/patrolplanner"));
            Assert.AreEqual("Program-Ideas", HelpPages.PageFor("program/ideas"));
            Assert.AreEqual("Proposed-Activities", HelpPages.PageFor("program/proposed"));
        }

        [TestMethod]
        public void APageWithAnIdInItsAddressHasItsOwnWikiPage()
        {
            Assert.AreEqual("Personal-Progress-Details", HelpPages.PageFor("progress/details/4ce3a7c4-b98f-3062-8779-6ebd619ec4e3"));
            Assert.AreEqual("Personal-Progress-Details", HelpPages.PageFor("/Progress/Details/abc?x=1"));
            Assert.IsNull(HelpPages.PageFor("progress/details/"), "no id, no such page");
        }

        [TestMethod]
        public void EveryPageInALevelsMenuOpensThatLevelsOwnHelp()
        {
            var levels = new[]
            {
                (Role: UserRole.PlainYouth, Menu: YouthMenu, Prefix: "Youth-"),
                (Role: UserRole.UnitCouncilYouth, Menu: CouncilMenu, Prefix: "Unit-Council-")
            };
            foreach (var (role, menu, prefix) in levels)
            {
                foreach (var address in menu)
                {
                    var page = HelpPages.PageFor(address, role);
                    Assert.IsNotNull(page, $"'{address}' for {role}");
                    StringAssert.StartsWith(page, prefix, $"'{address}'");
                    Assert.AreEqual(address == "", page == prefix + "Home", $"'{address}' has a page of its own, not the front page: {page}");
                    CollectionAssert.Contains(HelpPages.AllWikiPages.ToList(), page);
                }
            }
        }

        [TestMethod]
        public void ALeaderGetsTheLeadersHelp()
        {
            foreach (var address in LeaderMenu)
            {
                var page = HelpPages.PageFor(address, UserRole.Leader);
                Assert.IsNotNull(page, $"'{address}'");
                Assert.IsFalse(page.StartsWith("Youth-") || page.StartsWith("Unit-Council-"), $"'{address}': {page}");
            }
        }

        [TestMethod]
        public void ALevelsPagesAreNamedAfterTheLeadersPage()
        {
            Assert.AreEqual(HelpPages.WikiUrl + "/Youth-Logbook", HelpPages.UrlFor("Logbook/?x=1", UserRole.PlainYouth));
            Assert.AreEqual(HelpPages.WikiUrl + "/Unit-Council-Members", HelpPages.UrlFor("members", UserRole.UnitCouncilYouth));
            Assert.AreEqual("Youth-Personal-Progress-Details", HelpPages.PageFor("progress/details/abc", UserRole.PlainYouth));
            Assert.AreEqual("Unit-Council-Personal-Progress-Details", HelpPages.PageFor("progress/details/abc", UserRole.UnitCouncilYouth));
            Assert.AreEqual("Youth-Scouting-History", HelpPages.PageFor("scoutinghistory/member", UserRole.PlainYouth));
            Assert.AreEqual("Unit-Council-Scouting-History", HelpPages.PageFor("scoutinghistory/member", UserRole.UnitCouncilYouth));
        }

        [TestMethod]
        public void APageOutsideTheLevelsMenuOpensTheFrontPageOfItsHelp()
        {
            Assert.AreEqual("Youth-Home", HelpPages.PageFor("members", UserRole.PlainYouth));
            Assert.AreEqual("Unit-Council-Home", HelpPages.PageFor("badgeorder", UserRole.UnitCouncilYouth));
            Assert.IsNull(HelpPages.PageFor("logout", UserRole.PlainYouth));
            Assert.IsNull(HelpPages.PageFor("login", UserRole.UnitCouncilYouth));
        }

        [TestMethod]
        public void PagesWithNoHelpHaveNoLink()
        {
            Assert.IsNull(HelpPages.UrlFor("login"));
            Assert.IsNull(HelpPages.UrlFor("approvals/backup"));
            Assert.IsNull(HelpPages.UrlFor("logout"));
            Assert.IsNull(HelpPages.UrlFor("counter"));
            Assert.IsNull(HelpPages.UrlFor("no-such-page"));
        }

        [TestMethod]
        public void EveryWikiPageNameIsAValidWikiAddress()
        {
            Assert.IsTrue(HelpPages.AllWikiPages.Count >= 25);
            foreach (var page in HelpPages.AllWikiPages)
                Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(page, "^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$"), $"'{page}' must be words joined by hyphens, with no slash or space");
        }

        [TestMethod]
        public void TheExistingWikiPagesKeepTheirNames()
        {
            // These are the pages the wiki already has, so their links must not change
            foreach (var page in new[] { "Home-Page", "Members", "Program", "OAS", "SIA", "Milestone", "Logbook", "Wallchart", "Additional-Awards", "Approvals", "Personal-Progress", "Debug-Logs" })
                CollectionAssert.Contains(HelpPages.AllWikiPages.ToList(), page);
        }
    }
}
