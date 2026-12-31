using Topo.Model.SectionReport;
using Topo.Model.Wallchart;
using Topo.Services;

namespace TopoReportFunctionTest
{
    // What a Unit Council youth is not shown: other members' logbook totals on the Wallchart, and who is in each unit on the Section Report
    [TestClass]
    public class UnitCouncilYouthTests
    {
        [TestMethod]
        public void WallchartLeavesOutOnlyTheNightsAndKmColumns()
        {
            var shown = WallchartLayout.ShownColumns(true).ToList();
            Assert.AreEqual(WallchartLayout.Columns.Length - 2, shown.Count);
            CollectionAssert.DoesNotContain(shown, "Total Nights Camped");
            CollectionAssert.DoesNotContain(shown, "Total KMs Hiked");
            CollectionAssert.Contains(shown, "Total Progressions");
            CollectionAssert.AreEqual(WallchartLayout.Columns, WallchartLayout.ShownColumns(false).ToList());
        }

        [TestMethod]
        public void WallchartHeadingsAndCellsStillLineUpWithTheColumnsShown()
        {
            var scout = new WallchartItemModel { MemberName = "Amy", NightsCamped = 12, KMsHiked = 30, OASStageProgressions = 4, SIAAdventureSport = 1 };
            scout.Milestone1Presented = new DateTime(2026, 3, 5);
            var row = WallchartLayout.Build(new[] { scout }, false).Single().Rows.Single();

            foreach (var hide in new[] { false, true })
            {
                var columns = WallchartLayout.ShownColumns(hide).Count();
                Assert.AreEqual(columns, WallchartLayout.ShownGroups(hide).Sum(g => g.Span));
                Assert.AreEqual(columns, WallchartLayout.ShownCells(row, hide).Sum(c => c.Span));
            }

            var hidden = WallchartLayout.ShownCells(row, true).ToList();
            Assert.IsFalse(hidden.Any(c => c.Kind == WallchartCellKind.Count && (c.Count == 12 || c.Count == 30)));
            Assert.IsTrue(hidden.Any(c => c.Kind == WallchartCellKind.Count && c.Count == 4));
            Assert.AreEqual(10, WallchartLayout.ShownGroups(true).Single(g => g.Heading == "OUTDOOR ADVENTURE SKILLS").Span);
        }

        [TestMethod]
        public void SectionReportLeavesOutEveryName()
        {
            var unit = new SectionReportModel { UnitName = "Unit A", CurrentYouth = 3 };
            unit.NewMembers.Add(new NewMember { Name = "New Person", Origin = NewMemberOrigin.OffTheStreet });
            unit.Departed.Add(new DepartedMember { Id = "id-1", MemberNumber = "123", Name = "Gone Person", Source = "Now in Scouts", Status = DepartureStatus.MovedUp });
            unit.Leaders.Add(new LeaderEntry { Name = "A Leader", MemberNumber = "456" });
            unit.YouthHelpers.Add(new LeaderEntry { Name = "A Helper" });
            unit.NewLeaders.Add("New Leader");
            unit.OutsideLeaders.Add(new OutsideLeader { Key = "789", Name = "Old Leader", Source = "In Cub Unit", Status = OutsideLeaderStatus.LeftScouting });
            var report = new SectionReportSet { Sections = { unit } };

            report.LeaveOutMembers();

            Assert.IsTrue(report.HideMembers);
            Assert.IsTrue(unit.NewMembers.All(n => n.Name == ""));
            Assert.IsTrue(unit.Departed.All(d => d.Name == "" && d.Id == "" && d.MemberNumber == "" && d.Source == ""));
            Assert.IsTrue(unit.Leaders.Concat(unit.YouthHelpers).All(l => l.Name == ""));
            Assert.AreEqual(0, unit.NewLeaders.Count);
            Assert.IsTrue(unit.OutsideLeaders.All(l => l.Name == "" && l.Key == "" && l.Source == ""));
            // the counts are kept, only hidden
            Assert.AreEqual(1, unit.NewOffTheStreet);
            Assert.AreEqual(1, unit.MovedUp);
        }

        [TestMethod]
        public void WallchartWorkbookHidesTheNightsAndKmColumns()
        {
            SetEnvironment.SetSyncfusionLicense();
            var scouts = new List<WallchartItemModel> { new WallchartItemModel { MemberName = "Amy" } };
            var shown = new ReportService().GenerateWallchartWorkbook(scouts, "Group", "scout", "Unit", false).Worksheets[0];
            var hidden = new ReportService().GenerateWallchartWorkbook(scouts, "Group", "scout", "Unit", false, hideLogbookTotals: true).Worksheets[0];

            Assert.AreEqual(" Total Nights Camped", hidden.Range[6, 30].Text);
            Assert.AreEqual(" Total KMs Hiked", hidden.Range[6, 31].Text);
            Assert.IsTrue(shown.IsColumnVisible(30));
            Assert.IsTrue(shown.IsColumnVisible(31));
            Assert.IsFalse(hidden.IsColumnVisible(30));
            Assert.IsFalse(hidden.IsColumnVisible(31));
            Assert.IsTrue(hidden.IsColumnVisible(29));
            Assert.IsTrue(hidden.IsColumnVisible(32));
        }

        [TestMethod]
        public void SectionReportWorkbookLeavesOutTheMembersPart()
        {
            SetEnvironment.SetSyncfusionLicense();
            var unit = new SectionReportModel { UnitName = "Unit A", Section = "cub", CurrentYouth = 3 };
            unit.NewMembers.Add(new NewMember { Name = "New Person", Origin = NewMemberOrigin.OffTheStreet });
            foreach (var isGroup in new[] { false, true })
            {
                var report = new SectionReportSet { IsGroup = isGroup, Sections = { unit } };
                report.LeaveOutMembers();
                var sheet = new ReportService().GenerateSectionReportWorkbook(report, "Group", "cub", "Unit A").Worksheets[0];
                var text = Enumerable.Range(1, sheet.UsedRange.LastRow).SelectMany(r => new[] { sheet.Range[r, 1].Text, sheet.Range[r, 2].Text }).Where(t => !string.IsNullOrEmpty(t)).ToList();

                foreach (var left in new[] { "Members", "Youth", "New members", "Leaders" })
                {
                    CollectionAssert.DoesNotContain(text, left, $"{left} (group: {isGroup})");
                }
                Assert.IsFalse(text.Any(t => t.Contains("New Person")));
                Assert.IsTrue(text.Any(t => t.Contains("Awarded in the period")));
            }
        }
    }
}

namespace TopoReportFunctionTest
{
    // Who is a leader: adults are adult_leader in a unit; unit leaders, patrol leaders and APLs are youth
    [TestClass]
    public class UserRoleTests
    {
        private static Topo.Model.Login.Profile Profile(string[]? groupRoles = null, string[]? unitRoles = null) => new Topo.Model.Login.Profile
        {
            group = new Topo.Model.Login.Group { roles = groupRoles ?? new string[0] },
            unit = new Topo.Model.Login.Unit { roles = unitRoles ?? new[] { "unit-member" } }
        };

        private static Topo.Model.Login.MemberUnit Unit(string duty, bool council = false) => new Topo.Model.Login.MemberUnit { duty = duty, unit_council = council };

        [TestMethod]
        public void AnAdultLeaderDutyMakesALeaderEvenWithUnitCouncil()
        {
            var role = Topo.Model.Login.UserRoles.RoleOf(new[] { Profile(new[] { "group-leader" }, new[] { "unit-council" }) }, new[] { Unit("adult_leader", true) });
            Assert.AreEqual(Topo.Model.Login.UserRole.Leader, role);
            // an adult leader with no group role is still a leader
            Assert.AreEqual(Topo.Model.Login.UserRole.Leader, Topo.Model.Login.UserRoles.RoleOf(new[] { Profile() }, new[] { Unit("adult_leader") }));
        }

        [TestMethod]
        public void AUnitLeaderIsAYouthEvenWithAGroupLeaderRole()
        {
            Assert.AreEqual(Topo.Model.Login.UserRole.UnitCouncilYouth,
                Topo.Model.Login.UserRoles.RoleOf(new[] { Profile(new[] { "group-leader" }) }, new[] { Unit("unit_leader", true) }));
            Assert.AreEqual(Topo.Model.Login.UserRole.PlainYouth,
                Topo.Model.Login.UserRoles.RoleOf(new[] { Profile(new[] { "group-leader" }) }, new[] { Unit("unit_leader") }));
        }

        [TestMethod]
        public void UnitCouncilFromTheMemberRecordOrTheProfile()
        {
            Assert.AreEqual(Topo.Model.Login.UserRole.UnitCouncilYouth, Topo.Model.Login.UserRoles.RoleOf(new[] { Profile() }, new[] { Unit("member", true) }));
            Assert.AreEqual(Topo.Model.Login.UserRole.UnitCouncilYouth, Topo.Model.Login.UserRoles.RoleOf(new[] { Profile(unitRoles: new[] { "unit-council" }) }, new[] { Unit("member") }));
            Assert.AreEqual(Topo.Model.Login.UserRole.PlainYouth, Topo.Model.Login.UserRoles.RoleOf(new[] { Profile() }, new[] { Unit("member") }));
        }

        [TestMethod]
        public void AGroupLeaderInNoUnitIsALeader()
        {
            Assert.AreEqual(Topo.Model.Login.UserRole.Leader, Topo.Model.Login.UserRoles.RoleOf(new[] { Profile(new[] { "group-leader" }) }, new Topo.Model.Login.MemberUnit[0]));
        }

        [TestMethod]
        public void WithoutTheMemberRecordTheGroupRoleDecides()
        {
            Assert.AreEqual(Topo.Model.Login.UserRole.Leader, Topo.Model.Login.UserRoles.RoleOf(new[] { Profile(new[] { "group-leader" }, new[] { "unit-council" }) }, null));
            Assert.AreEqual(Topo.Model.Login.UserRole.UnitCouncilYouth, Topo.Model.Login.UserRoles.RoleOf(new[] { Profile(unitRoles: new[] { "unit-council" }) }, null));
            Assert.AreEqual(Topo.Model.Login.UserRole.PlainYouth, Topo.Model.Login.UserRoles.RoleOf(new[] { Profile() }, null));
        }
    }
}
