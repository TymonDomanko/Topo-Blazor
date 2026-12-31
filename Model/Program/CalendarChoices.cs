namespace Topo.Model.Program
{
    public static class CalendarChoices
    {
        // The calendars a page can read, by id and name: those switched on in Terrain, and the group's whether or not it is on.
        // includedGroupId is null when the group calendar is not to be added.
        public static Dictionary<string, string> ToRead(GetCalendarsResultModel? calendars, string? includedGroupId)
        {
            var choices = new Dictionary<string, string>();
            if (calendars?.own_calendars == null)
            {
                return choices;
            }

            foreach (var calendar in calendars.own_calendars.Where(c => c.selected || c.id == includedGroupId))
            {
                choices[calendar.id] = calendar.title;
            }
            foreach (var calendar in calendars.other_calendars.Where(c => c.selected))
            {
                choices[calendar.id] = calendar.title;
            }
            return choices;
        }

        // What starts ticked before anything is chosen: the group's calendar, when it is included and there is one
        public static string[] StartTicked(Dictionary<string, string> choices, string? includedGroupId) =>
            includedGroupId != null && choices.ContainsKey(includedGroupId) ? new[] { includedGroupId } : new string[0];
    }
}
