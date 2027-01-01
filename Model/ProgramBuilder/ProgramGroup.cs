using Topo.Model.Program;

namespace Topo.Model.ProgramBuilder
{
    // What Terrain has between the program's dates: the unit's activities, and the group's when its calendar could be read
    public class ProgramTerrainEvents
    {
        public List<GetEventResultModel> Events { get; set; } = new List<GetEventResultModel>();
        // False when there is no group calendar to read, so an activity of the group's that is missing can't be taken to be gone
        public bool GroupRead { get; set; }
    }

    // The group's activities in a unit's program. They are on the group's calendar, for every unit in the group to see, so only a group leader
    // changes them. Everyone else has them shown as Terrain has them.
    public static class ProgramGroup
    {
        public static bool IsGroupEvent(GetEventResultModel e) =>
            string.Equals(e.owner_type, "group", StringComparison.OrdinalIgnoreCase) || (e.owner_type == "" && e.invitees.Any(i => i.invitee_type == "group"));

        // One that is on the group's calendar already, and not just meant for it
        public static bool InTerrain(ProgramRow row) => row.ForGroup && row.TerrainEventId != "";

        public static bool Locked(ProgramRow row, bool canEditGroup) => InTerrain(row) && !canEditGroup;

        // Whether something is in Terrain in a way that taking it off the program would lose hold of: the group's, or one with copies on other
        // units' calendars
        public static bool IsHeld(ProgramRow row) => InTerrain(row) || row.Joint.Values.Any(id => id != "");

        // The row as the program keeps it: a section night's row is a copy made for the plan
        public static ProgramRow Kept(ProgramDraft draft, ProgramRow row) =>
            row.Kind == ProgramRowKind.SectionNight && draft.NightEdits.TryGetValue(ProgramPlanner.NightKey(row.Date), out var kept) ? kept
                : draft.Extras.FirstOrDefault(e => e.Id == row.Id) ?? row;

        // What the row says that Terrain keeps, as text, to tell whether it has been changed here since it was read
        public static string RowMark(ProgramRow row, DateTime date) => string.Join("\n", row.Activity.Trim(), row.Game.Trim(), row.Location.Trim(), row.Leader.Trim(), row.ChallengeArea,
            date.ToString("yyyy-MM-dd"), row.EndDate?.ToString("yyyy-MM-dd") ?? "", row.StartTime, row.EndTime, string.Join(",", row.ScoutMethod.OrderBy(m => m, StringComparer.Ordinal)));

        // The same for the activity in Terrain, to tell whether it has been changed there since
        public static string EventMark(GetEventResultModel e) => string.Join("\n", e.title.Trim(), e.description, e.location.Trim(), string.Join(",", e.organisers.Select(o => o.id)), e.challenge_area,
            e.start_datetime.ToString("O"), e.end_datetime.ToString("O"), string.Join(",", (e.review?.scout_method_elements ?? new string[0]).OrderBy(m => m, StringComparer.Ordinal)));

        public static void MarkRead(ProgramRow row, DateTime date, GetEventResultModel e)
        {
            row.RowAsRead = RowMark(row, date);
            row.EventAsRead = EventMark(e);
        }

        public static bool ChangedHere(ProgramRow row, DateTime date) => row.RowAsRead != RowMark(row, date);
    }
}
