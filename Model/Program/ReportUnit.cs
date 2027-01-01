namespace Topo.Model.Program
{
    // The name and section a report of some calendars goes under. The chosen unit's when there is one. Otherwise, with one calendar, the unit
    // it belongs to (or its own name when that is not one of the person's units), and with several, the group's name.
    public static class ReportUnit
    {
        // units and sections: by unit id. calendars: names by calendar id; a unit's own calendar has the unit's id.
        public static (string Name, string Section) For(string? unitId, IReadOnlyDictionary<string, string> units, IReadOnlyDictionary<string, string> sections,
            IReadOnlyDictionary<string, string> calendars, IReadOnlyCollection<string> selectedCalendars, string groupName)
        {
            if (!string.IsNullOrEmpty(unitId) && units.TryGetValue(unitId, out var chosen))
            {
                return (chosen, sections.GetValueOrDefault(unitId) ?? "");
            }
            if (selectedCalendars.Count != 1)
            {
                return (groupName, "");
            }

            var calendarId = selectedCalendars.First();
            var title = (calendars.GetValueOrDefault(calendarId) ?? "").Trim();
            var unit = units.ContainsKey(calendarId)
                ? calendarId
                : units.FirstOrDefault(u => title.Length > 0 && string.Equals(u.Value.Trim(), title, StringComparison.OrdinalIgnoreCase)).Key;
            if (unit != null)
            {
                return (units[unit], sections.GetValueOrDefault(unit) ?? "");
            }
            return (title.Length > 0 ? title : groupName, "");
        }
    }
}
