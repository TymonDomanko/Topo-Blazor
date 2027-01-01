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
