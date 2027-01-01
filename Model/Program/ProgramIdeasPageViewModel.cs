namespace Topo.Model.Program
{
    public enum ProgramIdeasRangeOption
    {
        Year,
        SixMonths,
        None,
        UserSet
    }

    public enum ProgramIdeaSortColumn
    {
        ActivityName,
        LastRunDate,
        TimesRun
    }

    public class ProgramIdeasPageViewModel
    {
        public string GroupName { get; set; } = string.Empty;
        public Dictionary<string, string> Calendars { get; set; } = new Dictionary<string, string>();
        public string[] SelectedCalendars { get; set; } = new string[0];
        public string CalendarErrorMessage { get; set; } = string.Empty;

        // The group's calendar starts selected when it is included, and with only one other calendar there is nothing to choose, so it does too
        public void SelectStartingCalendars(string? includedGroupId)
        {
            var others = Calendars.Keys.Where(id => id != includedGroupId).ToArray();
            SelectedCalendars = (others.Length == 1 ? others : new string[0]).Concat(CalendarChoices.StartTicked(Calendars, includedGroupId)).ToArray();
        }

        public ProgramIdeasRangeOption HistoryRange { get; set; } = ProgramIdeasRangeOption.None;
        public DateTime HistoryFromDate { get; set; } = DateTime.Now.AddYears(-1);

        public ProgramIdeasRangeOption HighlightRange { get; set; } = ProgramIdeasRangeOption.SixMonths;
        public DateTime HighlightFromDate { get; set; } = DateTime.Now.AddMonths(-6);

        public List<ProgramIdeaItemModel>? Ideas { get; set; }
        public bool FetchFailed { get; set; }

        public ProgramIdeaSortColumn SortColumn { get; set; } = ProgramIdeaSortColumn.ActivityName;
        public bool SortDescending { get; set; } = false;
    }
}
