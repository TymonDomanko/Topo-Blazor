using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Microsoft.VisualBasic;
using Newtonsoft.Json;
using Topo.Model.Common;
using Topo.Model.Program;
using Topo.Model.ReportGeneration;
using Topo.Services;

namespace Topo.Controller
{
    public class ProgramController : ComponentBase, IDisposable
    {
        [Inject]
        public StorageService _storageService { get; set; }

        [Inject]
        public IProgramService _programService { get; set; }

        [Inject]
        IJSRuntime JS { get; set; }

        [Inject]
        public IReportService _reportService { get; set; }

        [Inject]
        public NavigationManager NavigationManager { get; set; }

        [Inject]
        public IMembersService _membersService { get; set; }

        public ElementReference _select2Reference;


        public ProgramPageViewModel model = new ProgramPageViewModel();
        private string groupCalendarId = string.Empty;
        private string projectPatrolCalendarId = string.Empty;

        private JsonSerializerSettings _settings = new JsonSerializerSettings
        {
            DateParseHandling = DateParseHandling.None
        };

        public bool Loading;
        public string Progress = "";
        private bool _select2Bound;
        private DotNetObjectReference<ProgramController>? _selfReference;
        // Set when the calendars were selected in code, to show and read them after the next render
        private bool _showCalendars;
        // The calendar ticked with the unit
        private string? _unitCalendarId;
        // The group calendar goes with the unit's, and stays as the person left it when they pick another unit
        private bool _groupTicked;
        // The calendar is read again a moment after the calendars or dates change, rather than from a button
        private readonly AutoRun _auto = new AutoRun();
        private const int DateDelayMilliseconds = 800;

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                await JS.InvokeVoidAsync("BindSelect2");
                _selfReference = DotNetObjectReference.Create(this);
                await JS.InvokeVoidAsync("bindSelect2Change", _select2Reference, _selfReference);
            }

            // the calendars arrive after the first render, so the box is told what is selected once they are in the list
            if (_showCalendars)
            {
                _showCalendars = false;
                await JS.InvokeVoidAsync("setSelectedValues", _select2Reference, model.SelectedCalendars);
                model.CalendarErrorMessage = "";
                if (model.SelectedCalendars.Length == 0)
                {
                    _auto.Stop();
                    model.Events = null;
                    Loading = false;
                    Progress = "";
                }
                else
                {
                    await _auto.RunAsync(LoadEvents);
                }
                // nothing else redraws the page once a read that began after the render has finished
                StateHasChanged();
            }
        }

        public void Dispose()
        {
            _auto.Dispose();
            _selfReference?.Dispose();
        }

        // Called from the calendar picker when the person changes the selection
        [JSInvokable]
        public async Task OnCalendarsChanged()
        {
            if (!await GetSelections(_select2Reference))
            {
                _auto.Stop();
                model.Events = null;
                Loading = false;
                Progress = "";
                StateHasChanged();
                return;
            }
            await _auto.RunAsync(LoadEvents);
            StateHasChanged();
        }

        internal async Task DatesChanged()
        {
            if (model.SelectedCalendars == null || model.SelectedCalendars.Length == 0)
            {
                return;
            }
            await _auto.RunAsync(LoadEvents, DateDelayMilliseconds);
        }

        protected override async Task OnInitializedAsync()
        {
            if (!_storageService.IsAuthenticated)
                NavigationManager.NavigateTo("index");

            model.GroupName = _storageService.GroupNameDisplay;
            model.Units = _storageService.Units;
            var calendars = await _programService.GetCalendars();
            model.Calendars = calendars;
            var quarter = (DateTime.Now.Month + 2) / 3;
            var quarterStartMonth = (quarter - 1) * 3 + 1;
            model.CalendarSearchFromDate = new DateTime(DateTime.Now.Year, quarterStartMonth, 1);
            model.CalendarSearchToDate = model.CalendarSearchFromDate.AddMonths(4).AddDays(-1);
            model.DateErrorMessage = "";
            _groupTicked = CalendarChoices.StartTicked(model.Calendars, _storageService.IncludedGroupCalendarId).Length > 0;
            SelectUnit(_storageService.UnitId);
            _showCalendars = true;
        }

        internal void UnitChange(ChangeEventArgs e)
        {
            SelectUnit(e.Value?.ToString() ?? "");
            // the box is changed and the events read once this has been drawn
            _showCalendars = true;
        }

        // The unit's calendar and the group's are ticked with the unit, in place of the last unit's; calendars picked by hand stay as they are
        private void SelectUnit(string unitId)
        {
            model.UnitId = unitId;
            _storageService.UnitId = unitId;
            model.UnitName = _storageService.UnitName;

            var groupId = _storageService.GroupId;
            var calendars = model.SelectedCalendars.Where(c => c != _unitCalendarId && c != groupId).ToList();
            _unitCalendarId = CalendarMatcher.FindForUnit(CalendarMatcher.WithoutGroup(model.Calendars, groupId), model.UnitName);
            if (_unitCalendarId != null && !calendars.Contains(_unitCalendarId))
            {
                calendars.Add(_unitCalendarId);
            }
            if (_groupTicked)
            {
                calendars.Add(groupId!);
            }
            model.SelectedCalendars = calendars.ToArray();
        }

        public async Task<bool> GetSelections(ElementReference elementReference)
        {
            model.SelectedCalendars = (await JS.InvokeAsync<List<string>>("getSelectedValues", _select2Reference)).ToArray<string>();
            _groupTicked = model.SelectedCalendars.Contains(_storageService.GroupId);
            model.CalendarErrorMessage = "";

            if (model.SelectedCalendars == null || model.SelectedCalendars.Length == 0)
            {
                model.CalendarErrorMessage = "Please select at least one calendar";
                return false;
            }
            return true;
        }

        // Reads the events of the chosen calendars. A read that has been overtaken by a newer change stops, and leaves the page to the newer one.
        private async Task LoadEvents(CancellationToken cancellationToken)
        {
            model.DateErrorMessage = "";
            if (model.CalendarSearchToDate < model.CalendarSearchFromDate)
            {
                model.DateErrorMessage = "The search to date must be after the search from date.";
                model.Events = null;
                return;
            }

            Loading = true;
            // one read at a time switches the calendars, whatever page asked for it
            using var calendarLock = await _programService.LockCalendarsAsync(cancellationToken);
            await _programService.SetCalendar(model.SelectedCalendars);
            try
            {
                var events = await _programService.GetEventsForDates(model.CalendarSearchFromDate, model.CalendarSearchToDate, cancellationToken,
                    step => { if (!cancellationToken.IsCancellationRequested) { Progress = step; InvokeAsync(StateHasChanged); } });
                cancellationToken.ThrowIfCancellationRequested();
                model.Events = events.OrderBy(e => e.StartDateTime).ToList();
            }
            finally
            {
                await _programService.ResetCalendar();
                if (!cancellationToken.IsCancellationRequested)
                {
                    Loading = false;
                    Progress = "";
                }
            }
        }

        internal async Task EventAttendanceClick(string eventId)
        {
            var groupName = _storageService.GroupName ?? "Group Name";
            var unitName = _storageService.UnitName ?? "Unit Name";
            var section = _storageService.Section;

            var eventListModel = await _programService.GetAttendanceForEvent(eventId);
            var serialisedEventListModel = JsonConvert.SerializeObject(eventListModel);
            var report = await _reportService.GetEventAttendanceReport(groupName, section, unitName, OutputType.Excel, serialisedEventListModel);

            var fileName = $"Attendance_{unitName.Replace(' ', '_')}_{eventListModel.EventDisplay.Replace(' ', '_')}.xlsx";

            // Send the data to JS to actually download the file
            await JS.InvokeVoidAsync("BlazorDownloadFile", fileName, "application/vnd.ms-excel", report);
        }

        internal async Task AttendanceReportPdfClick()
        {
            byte[] report = await AttendanceReport(OutputType.PDF);
            var fileName = $"Attendance_Report_{_storageService.UnitName.Replace(' ', '_')}.pdf";

            // Send the data to JS to actually download the file
            await JS.InvokeVoidAsync("BlazorDownloadFile", fileName, "application/pdf", report);
        }

        internal async Task AttendanceReportXlsxClick()
        {
            byte[] report = await AttendanceReport(OutputType.Excel);
            var fileName = $"Attendance_Report_{_storageService.UnitName.Replace(' ', '_')}.xlsx";

            // Send the data to JS to actually download the file
            await JS.InvokeVoidAsync("BlazorDownloadFile", fileName, "application/vnd.ms-excel", report);
        }

        private async Task<byte[]> AttendanceReport(OutputType outputType = OutputType.PDF)
        {
            var groupName = _storageService.GroupName ?? "Group Name";
            var unitName = _storageService.UnitName ?? "Unit Name";
            var section = _storageService.Section;

            var attendanceReportData = await _programService.GenerateAttendanceReportData(model.CalendarSearchFromDate, model.CalendarSearchToDate, model.SelectedCalendars);
            var serialisedAttendanceReportData = JsonConvert.SerializeObject(attendanceReportData);
            var report = await _reportService.GetAttendanceReport(groupName, section, unitName, outputType, serialisedAttendanceReportData, model.CalendarSearchFromDate, model.CalendarSearchToDate);

            return report;
        }

        internal async Task TermProgramReportXlsxClick()
        {
            byte[] report = await TermProgramReport(OutputType.Excel);
            var fileName = $"Term_Program_{_storageService.UnitName.Replace(' ', '_')}.xlsx";

            // Send the data to JS to actually download the file
            await JS.InvokeVoidAsync("BlazorDownloadFile", fileName, "application/vnd.ms-excel", report);
        }

        internal async Task TermProgramReportPdfClick()
        {
            byte[] report = await TermProgramReport(OutputType.PDF);
            var fileName = $"Term_Program_{_storageService.UnitName.Replace(' ', '_')}.pdf";

            // Send the data to JS to actually download the file
            await JS.InvokeVoidAsync("BlazorDownloadFile", fileName, "application/pdf", report);
        }

        private async Task<byte[]> TermProgramReport(OutputType outputType = OutputType.PDF)
        {
            var groupName = _storageService.GroupName ?? "Group Name";
            var unitName = _storageService.UnitName ?? "Unit Name";
            var section = _storageService.Section;

            var serialisedTermProgramData = JsonConvert.SerializeObject(model.Events, _settings);
            var report = await _reportService.GetTermProgramReport(groupName, section, unitName, outputType, serialisedTermProgramData);

            return report;
        }


    }

}
