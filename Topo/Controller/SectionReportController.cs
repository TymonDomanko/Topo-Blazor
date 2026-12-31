using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Newtonsoft.Json;
using Topo.Model.Members;
using Topo.Model.Program;
using Topo.Model.ReportGeneration;
using Topo.Model.UnitReport;
using Topo.Model.SectionReport;
using Topo.Model.Cache;
using Topo.Services;

namespace Topo.Controller
{
    public class SectionReportController : ComponentBase
    {
        [Inject]
        public StorageService _storageService { get; set; }

        [Inject]
        public IProgramService _programService { get; set; }

        [Inject]
        public ISectionReportService _sectionReportService { get; set; }

        [Inject]
        public IReportService _reportService { get; set; }

        [Inject]
        public IMembersService _membersService { get; set; }

        [Inject]
        public Blazored.LocalStorage.ILocalStorageService _localStorageService { get; set; }

        [Inject]
        IJSRuntime JS { get; set; }

        [Inject]
        public NavigationManager NavigationManager { get; set; }

        public SectionReportPageViewModel model = new SectionReportPageViewModel();
        public SectionReportResult? Result;
        public bool Busy;
        public string Progress = "";

        // More than one unit ticked makes it a group report
        public bool IsGroup => model.SelectedUnits.Count > 1;
        // What the downloads are called: the report's own title
        public string ReportName => Result?.Report.IsGroup == true ? "Group Report" : "Section Report";
        // A Unit Council youth gets the unit's activities and awards, but not who is in it
        public bool HideMembers => !_storageService.IsLeader;
        public bool AllUnitsSelected => model.Units.Count > 0 && model.SelectedUnits.Count == model.Units.Count;

        private static string RosterKey(string unitId) => $"SectionReportRoster_{unitId}";
        private static string NotLeadersKey(string unitId) => $"SectionReportNotLeaders_{unitId}";
        private static string LeaderStatusKey(string unitId) => $"SectionReportLeaderStatus_{unitId}";

        // The adults the report counts as leaders of each ticked unit, for the leader to say which are not (a group leader, say)
        public Dictionary<string, List<MemberListModel>> LeadersByUnit = new Dictionary<string, List<MemberListModel>>();
        // Who has been said not to be a leader of each unit, kept in this browser so it applies to the next report too
        public Dictionary<string, HashSet<string>> NotLeaders = new Dictionary<string, HashSet<string>>();
        public bool ShowLeaders;
        public bool LoadingLeaders;

        public bool IsNotLeader(string unitId, MemberListModel member) =>
            NotLeaders.TryGetValue(unitId, out var keys) && keys.Contains(SectionReportBuilder.KeyOf(member));

        internal async Task ShowLeadersClick()
        {
            LoadingLeaders = true;
            using var leadersScope = CacheScope.Begin(CacheMode.Fresh);
            try
            {
                foreach (var unitId in model.Units.Keys.Where(model.SelectedUnits.Contains))
                {
                    var members = await _membersService.GetMembersAsync(unitId);
                    LeadersByUnit[unitId] = UnitReportBuilder.LeadersOf(members).OrderBy(m => m.last_name).ThenBy(m => m.first_name).ToList();
                    NotLeaders[unitId] = await ReadNotLeaders(unitId);
                }
                ShowLeaders = true;
            }
            catch (Exception)
            {
                model.ErrorMessage = "Couldn't read the units' leaders.";
            }
            finally
            {
                LoadingLeaders = false;
            }
        }

        internal async Task SetNotLeader(string unitId, MemberListModel member, bool notLeader)
        {
            if (!NotLeaders.TryGetValue(unitId, out var keys))
            {
                keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                NotLeaders[unitId] = keys;
            }
            if (notLeader)
            {
                keys.Add(SectionReportBuilder.KeyOf(member));
            }
            else
            {
                keys.Remove(SectionReportBuilder.KeyOf(member));
            }
            Result = null;
            await _localStorageService.SetItemAsync(NotLeadersKey(unitId), keys.ToList());
        }

        // Storage that can't be read back is the same as nobody having been set aside
        private async Task<HashSet<string>> ReadNotLeaders(string unitId)
        {
            try
            {
                var keys = await _localStorageService.GetItemAsync<List<string>>(NotLeadersKey(unitId));
                return new HashSet<string>(keys ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
        }

        // Kept in this browser, so the next report shows the same status
        internal async Task SetLeaderStatus(LeaderStatusChoice choice)
        {
            if (Result == null || !Result.Inputs.TryGetValue(choice.UnitId, out var input))
            {
                return;
            }
            if (choice.Status == null)
            {
                input.LeaderStatuses.Remove(choice.Key);
            }
            else
            {
                input.LeaderStatuses[choice.Key] = choice.Status.Value;
            }
            var index = Result.Report.Sections.FindIndex(s => s.UnitId == choice.UnitId);
            Result.Report.Sections[index] = SectionReportBuilder.Rebuild(input, Result.Report.Sections[index]);
            await _localStorageService.SetItemAsync(LeaderStatusKey(choice.UnitId), input.LeaderStatuses);
        }

        private async Task<Dictionary<string, OutsideLeaderStatus>> ReadLeaderStatuses(string unitId)
        {
            try
            {
                var statuses = await _localStorageService.GetItemAsync<Dictionary<string, OutsideLeaderStatus>>(LeaderStatusKey(unitId));
                return statuses ?? new Dictionary<string, OutsideLeaderStatus>();
            }
            catch (Exception)
            {
                return new Dictionary<string, OutsideLeaderStatus>();
            }
        }

        protected override async Task OnInitializedAsync()
        {
            if (!_storageService.IsAuthenticated)
            {
                NavigationManager.NavigateTo("index");
                return;
            }

            model.GroupName = _storageService.GroupNameDisplay;
            model.Units = _storageService.Units ?? new Dictionary<string, string>();
            model.Calendars = await _programService.GetCalendars();
            model.SelectedCalendars.UnionWith(CalendarChoices.StartTicked(model.Calendars, _storageService.IncludedGroupCalendarId));
            SetPeriod(ThisQuarterStart(), ThisQuarterStart().AddMonths(3).AddDays(-1));
            if (!string.IsNullOrEmpty(_storageService.UnitId) && model.Units.ContainsKey(_storageService.UnitId))
            {
                ToggleUnit(_storageService.UnitId, true);
            }
        }

        // The calendar named after a unit, if there is one
        private string? CalendarOf(string unitId) => CalendarMatcher.FindForUnit(CalendarMatcher.WithoutGroup(model.Calendars, _storageService.GroupId), model.Units[unitId]);

        internal void ToggleUnit(string unitId, bool selected)
        {
            if (selected)
            {
                model.SelectedUnits.Add(unitId);
            }
            else
            {
                model.SelectedUnits.Remove(unitId);
            }
            Result = null;
            ShowLeaders = false;

            // a unit's calendar is ticked and unticked with it; any other calendar ticked by hand stays as it is
            var calendar = CalendarOf(unitId);
            if (calendar != null)
            {
                if (selected)
                {
                    model.SelectedCalendars.Add(calendar);
                }
                else
                {
                    model.SelectedCalendars.Remove(calendar);
                }
            }
            if (model.SelectedUnits.Count == 1)
            {
                _storageService.UnitId = model.SelectedUnits.First();
            }
        }

        internal void ToggleAllUnits(bool selected)
        {
            foreach (var unitId in model.Units.Keys)
            {
                if (selected != model.SelectedUnits.Contains(unitId))
                {
                    ToggleUnit(unitId, selected);
                }
            }
        }

        internal void ToggleCalendar(string calendarId, bool selected)
        {
            if (selected)
            {
                model.SelectedCalendars.Add(calendarId);
            }
            else
            {
                model.SelectedCalendars.Remove(calendarId);
            }
        }

        public List<List<KeyValuePair<string, string>>> CalendarColumns() => CalendarMatcher.Columns(model.Calendars);

        private static DateTime ThisQuarterStart() => new DateTime(DateTime.Today.Year, (DateTime.Today.Month - 1) / 3 * 3 + 1, 1);

        private void SetPeriod(DateTime from, DateTime to)
        {
            model.From = from;
            model.To = to;
        }

        internal void LastMonth()
        {
            var firstOfThisMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            SetPeriod(firstOfThisMonth.AddMonths(-1), firstOfThisMonth.AddDays(-1));
        }

        internal void ThisQuarter() => SetPeriod(ThisQuarterStart(), ThisQuarterStart().AddMonths(3).AddDays(-1));

        internal void LastQuarter() => SetPeriod(ThisQuarterStart().AddMonths(-3), ThisQuarterStart().AddDays(-1));

        internal void ThisYear() => SetPeriod(new DateTime(DateTime.Today.Year, 1, 1), new DateTime(DateTime.Today.Year, 12, 31));

        // When the oldest of what the report on show was made from was read
        public DateTime? ReadUtc;

        // The report uses what the data cache holds while it is in date; "Refresh data" reads everything for it again
        internal Task GenerateClick() => Generate(CacheMode.Fresh);

        internal Task RefreshClick() => Generate(CacheMode.Reread);

        private async Task Generate(CacheMode mode)
        {
            model.ErrorMessage = "";
            model.Message = "";
            if (model.SelectedUnits.Count == 0)
            {
                model.ErrorMessage = "Please select at least one unit.";
            }
            else if (model.To < model.From)
            {
                model.ErrorMessage = "The to date must be after the from date.";
            }
            if (model.ErrorMessage != "")
            {
                return;
            }

            // in the order the units are listed
            var unitIds = model.Units.Keys.Where(model.SelectedUnits.Contains).ToList();
            var request = new SectionReportRequest
            {
                UnitIds = unitIds,
                IsGroup = IsGroup,
                From = model.From,
                To = model.To
            };
            foreach (var unitId in unitIds)
            {
                // a unit reads its events from its own calendar and from any calendar that is not another ticked unit's
                // (a group calendar, say), so a joint event is listed under each unit that is in the report
                var otherUnitCalendars = unitIds.Where(id => id != unitId).Select(CalendarOf).Where(c => c != null).ToHashSet();
                request.CalendarIdsByUnit[unitId] = model.SelectedCalendars.Where(c => !otherUnitCalendars.Contains(c)).ToArray();
                var saved = await ReadRoster(unitId);
                if (saved != null)
                {
                    request.PreviousRosters[unitId] = saved;
                }
                request.NotLeadersByUnit[unitId] = await ReadNotLeaders(unitId);
                request.LeaderStatusesByUnit[unitId] = await ReadLeaderStatuses(unitId);
            }

            Busy = true;
            // a report being read again stays on show until the new one is in
            if (mode != CacheMode.Reread)
            {
                Result = null;
            }
            try
            {
                // a report still on show is the one being read again
                using var scope = CacheScope.Begin(mode, behindShownData: Result != null);
                var result = await _sectionReportService.GetSectionReport(request, step => { Progress = step; InvokeAsync(StateHasChanged); });
                if (mode == CacheMode.Reread)
                {
                    KeepDepartures(result);
                }
                if (HideMembers)
                {
                    result.Report.LeaveOutMembers();
                    result.Rosters.Clear();
                }
                Result = result;
                ReadUtc = scope.OldestUtc;
            }
            catch (Exception)
            {
                model.ErrorMessage = "Couldn't build the report.";
            }
            finally
            {
                Busy = false;
                Progress = "";
            }
        }

        // Who left, as already chosen on the report being shown, stays chosen when it is read again
        private void KeepDepartures(SectionReportResult result)
        {
            var chosen = (Result?.Report.Sections ?? new List<Topo.Model.SectionReport.SectionReportModel>())
                .SelectMany(s => s.Departed.Where(d => d.Status != Topo.Model.SectionReport.DepartureStatus.Unset).Select(d => (key: (s.UnitId, d.Id, d.MemberNumber), d.Status)))
                .GroupBy(d => d.key).ToDictionary(g => g.Key, g => g.First().Status);
            foreach (var section in result.Report.Sections)
            {
                foreach (var departed in section.Departed)
                {
                    if (chosen.TryGetValue((section.UnitId, departed.Id, departed.MemberNumber), out var status))
                    {
                        departed.Status = status;
                    }
                }
            }
        }

        // A roster that can't be read back (cleared or changed storage) is the same as none having been saved
        private async Task<Topo.Model.SectionReport.RosterSnapshot?> ReadRoster(string unitId)
        {
            try
            {
                return await _localStorageService.GetItemAsync<Topo.Model.SectionReport.RosterSnapshot>(RosterKey(unitId));
            }
            catch (Exception)
            {
                return null;
            }
        }

        internal async Task DownloadClick(OutputType outputType)
        {
            if (Result == null || Busy)
            {
                return;
            }

            var report = Result.Report;
            var first = report.Sections.FirstOrDefault();
            var unitName = report.IsGroup ? "Group" : first?.UnitName ?? "";
            // the logo is the section being reported on (the first unit's, for a group)
            var bytes = await _reportService.GetSectionReport(_storageService.GroupName ?? "Group Name", first?.Section ?? "", unitName, outputType, JsonConvert.SerializeObject(report));
            var isPdf = outputType == OutputType.PDF;
            var fileName = $"{(report.IsGroup ? "GroupReport" : "SectionReport")}_{unitName.Replace(' ', '_')}_{report.From:yyyy-MM-dd}_{report.To:yyyy-MM-dd}" + (isPdf ? ".pdf" : ".xlsx");
            await JS.InvokeVoidAsync("BlazorDownloadFile", fileName, isPdf ? "application/pdf" : "application/vnd.ms-excel", bytes);

            if (model.SaveRoster && !HideMembers)
            {
                foreach (var roster in Result.Rosters)
                    await _localStorageService.SetItemAsync(RosterKey(roster.Key), roster.Value);
                model.Message = "Rosters saved: the next report will name who has joined or left since this one.";
            }
        }
    }
}
