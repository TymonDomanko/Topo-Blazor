namespace Topo.Model.Login
{
    // Leaders see everything. Unit Council youth see the unit's pages, but only their own logbook and history.
    // Plain youth see only their own record.
    public enum UserRole
    {
        Leader,
        UnitCouncilYouth,
        PlainYouth
    }

    // The signed-in member's own units, from members/{id}: their duty in each and whether they are on its unit council
    public class GetMemberResultModel
    {
        public MemberUnit[]? units { get; set; }
    }

    public class MemberUnit
    {
        public string? id { get; set; }
        public string? section { get; set; }
        public string? duty { get; set; }
        public bool unit_council { get; set; }
    }

    // What decided the role, for the Diagnostics page
    public enum UserRoleReason
    {
        AdultLeaderDuty,
        GroupRoleInNoYouthUnit,
        // The member's units couldn't be read, so a group role was all there was to go on
        GroupRoleOnly,
        OnUnitCouncil,
        NotOnUnitCouncil
    }

    public static class UserRoles
    {
        private static bool HasGroupLeaderRole(IEnumerable<Profile> profiles) =>
            profiles.Any(p => p.group?.roles != null && p.group.roles.Any(x => x == "group-leader" || x.StartsWith("support-leader-group-")));

        // Whether the member is a group leader of the group, whose calendar they can then change
        public static bool IsGroupLeader(IEnumerable<Profile> profiles, string groupId) =>
            groupId != "" && profiles.Any(p => p.group?.id == groupId && p.group.roles != null && p.group.roles.Contains("group-leader"));

        // Whether the member's role in the unit is one that changes what it has. A youth's is not (seen as unit-member and unit-submission-write).
        public static bool CanWriteUnit(Profile profile) => profile.unit?.roles != null && profile.unit.roles.Contains("unit-write");

        private static bool HasUnitCouncilRole(IEnumerable<Profile> profiles) =>
            profiles.Any(p => p.unit?.roles != null && p.unit.roles.Any(x => x == "unit-council"));

        // An adult is someone with the adult_leader duty in a unit. Unit leaders, patrol leaders and assistant patrol leaders
        // are youth. A group leader role still counts as an adult when the member is in no unit as a youth (a group leader
        // who isn't in a unit), and is all there is to go on when the member's units couldn't be read.
        // Leaders often have unit-council too, so the adult test comes first.
        public static UserRole RoleOf(IEnumerable<Profile> profiles, IEnumerable<MemberUnit>? units) => Decide(profiles, units).Role;

        public static (UserRole Role, UserRoleReason Reason) Decide(IEnumerable<Profile> profiles, IEnumerable<MemberUnit>? units)
        {
            var profileList = profiles.ToList();
            if (units == null)
            {
                if (HasGroupLeaderRole(profileList))
                {
                    return (UserRole.Leader, UserRoleReason.GroupRoleOnly);
                }
                return HasUnitCouncilRole(profileList)
                    ? (UserRole.UnitCouncilYouth, UserRoleReason.OnUnitCouncil)
                    : (UserRole.PlainYouth, UserRoleReason.NotOnUnitCouncil);
            }

            var unitList = units.ToList();
            if (unitList.Any(u => u.duty == "adult_leader"))
            {
                return (UserRole.Leader, UserRoleReason.AdultLeaderDuty);
            }
            var isYouthInAUnit = unitList.Any(u => u.duty == "member" || u.duty == "unit_leader");
            if (HasGroupLeaderRole(profileList) && !isYouthInAUnit)
            {
                return (UserRole.Leader, UserRoleReason.GroupRoleInNoYouthUnit);
            }
            if (unitList.Any(u => u.unit_council) || HasUnitCouncilRole(profileList))
            {
                return (UserRole.UnitCouncilYouth, UserRoleReason.OnUnitCouncil);
            }
            return (UserRole.PlainYouth, UserRoleReason.NotOnUnitCouncil);
        }
    }
}
