using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System.Globalization;
using Topo.Model;
using Topo.Model.Approvals;
using Topo.Model.BadgeStore;
using Topo.Model.Program;
using System;
using Topo.Model.Members;

namespace Topo.Services
{
    public interface IProgramService
    {
        // The calendars a page can read: those switched on in Terrain, and the group's even when it is off (unless that is turned off in Settings)
        public Task<Dictionary<string, string>> GetCalendars();
        // Every calendar the user has, whether or not it is switched on in Terrain, by id and name. Like GetCalendars it keeps what is on now, which
        // ResetCalendar puts back.
        public Task<Dictionary<string, string>> GetAllCalendars();
        // Held while the calendars are switched for a read and put back, as only one read can do that at a time
        public Task<IDisposable> LockCalendarsAsync(CancellationToken cancellationToken = default);
        public Task SetCalendar(string calendarId);
        public Task SetCalendar(string[] calendarIds);
        public Task ResetCalendar();
        // Reads with the given calendars switched on, one such read at a time, and puts the selection back
        public Task<T> WithCalendarsAsync<T>(string[] calendarIds, Func<Task<T>> read, CancellationToken cancellationToken = default);
        // A list of events through the data cache: a page showing what is held gets the kept list first, and it is read from Terrain every time
        // (see DataCache.CheckedReadAsync). read lists them, giving null when Terrain would not. Null when there is no list to give.
        public Task<List<Event>?> ListedEventsAsync(string[]? calendarIds, DateTime from, DateTime to, Func<Task<IEnumerable<Event>?>> read);
        // The events between the dates on the given calendars, which are switched on while they are listed
        public Task<List<EventListModel>> GetEventsForDates(DateTime fromDate, DateTime toDate, string[] calendarIds, CancellationToken cancellationToken = default, Action<string>? progress = null);
        public Task<List<AwardEventChoice>> GetEventChoices(DateTime fromDate, DateTime toDate, string unitId);
        public Task<HashSet<string>> GetAttendedMemberIds(string eventId);
        public Task<EventListModel> GetAttendanceForEvent(string eventId);
        public Task<AttendanceReportModel> GenerateAttendanceReportData(DateTime fromDate, DateTime toDate, string[] selectedCalendars);
        public Task<List<MemberListModel>> GetInviteesForEvent(string eventId, IEnumerable<string> unitIds);
        public Task<List<MemberListModel>> GetMembersForUnits(IEnumerable<string> unitIds);
        public Task<List<ProgramIdeaItemModel>?> GetProgramIdeas(DateTime fromDate, DateTime? highlightFromDate, string[] selectedCalendars);
        public Task<List<ProposedActivityModel>?> GetProposedActivities(DateTime? since = null);
    }

    // Terrain did not say which calendars are switched on, so they can't be switched for a read and put back
    public class CalendarsNotReadException : Exception
    {
        public CalendarsNotReadException() : base("Couldn't read the calendars from Terrain.")
        {
        }
    }

    public class ProgramService : IProgramService
    {
        private readonly StorageService _storageService;
        private readonly ITerrainAPIService _terrainAPIService;
        private readonly IMembersService _memberService;

        private GetCalendarsResultModel _getCalendarsResultModel;
        // True from when the calendars are switched until they are put back. What is kept to put back is only taken when they are not switched, so a
        // second read that starts before the first has put them back does not keep the switched ones as what to put back.
        private bool _switched;

        public Task<IDisposable> LockCalendarsAsync(CancellationToken cancellationToken = default) => _locks.CalendarsAsync(cancellationToken);

        private readonly ITerrainLocks _locks;

        private readonly Topo.Model.Cache.DataCache _dataCache;

        public ProgramService(StorageService storageService, ITerrainAPIService terrainAPIService, IMembersService membersService, ITerrainLocks locks, Topo.Model.Cache.DataCache dataCache)
        {
            _dataCache = dataCache;
            _locks = locks;
            _storageService = storageService;
            _terrainAPIService = terrainAPIService;
            _memberService = membersService;
        }

        private string GetUser()
        {
            var userId = "";
            if (_storageService.GetProfilesResult != null && _storageService.GetProfilesResult.profiles != null && _storageService.GetProfilesResult.profiles.Length > 0)
            {
                userId = _storageService.GetProfilesResult.profiles[0].member?.id;
            }
            return userId ?? "";
        }

        // What the user has switched on now, kept to put back; while the calendars are switched it is what was kept before they were
        // Gives false when Terrain did not give them.
        private async Task<bool> ReadCalendars()
        {
            var read = await _terrainAPIService.GetCalendarsAsync(GetUser());
            if (!_switched && read != null)
            {
                _getCalendarsResultModel = read;
            }
            return read != null;
        }

        // Without knowing what is on now there is nothing to put back, so the calendars are not switched at all
        private async Task ReadCalendarsToSwitch()
        {
            if (!await ReadCalendars())
            {
                throw new CalendarsNotReadException();
            }
        }

        public Task<List<Event>?> ListedEventsAsync(string[]? calendarIds, DateTime from, DateTime to, Func<Task<IEnumerable<Event>?>> read)
        {
            var calendars = calendarIds == null ? (_storageService.IncludedGroupCalendarId == null ? "selected" : "selected+group") : string.Join(",", calendarIds.OrderBy(c => c, StringComparer.Ordinal));
            var key = $"{_storageService.CacheKeyPrefix}|list|{calendars}|{from:yyyy-MM-dd}|{to:yyyy-MM-dd}";
            return _dataCache.CheckedReadAsync(key, async () =>
            {
                List<Event>? events;
                try
                {
                    events = (await read())?.ToList();
                }
                catch (CalendarsNotReadException)
                {
                    // the calendars were left alone, so there is no list, the same as when Terrain does not give one
                    events = null;
                }
                // an event whose entry in the list is new or has changed has what was kept of it dropped, so that it is read again
                foreach (var listed in events ?? new List<Event>())
                {
                    await _terrainAPIService.CheckListedEventAsync(listed);
                }
                return events;
            });
        }

        public async Task<T> WithCalendarsAsync<T>(string[] calendarIds, Func<Task<T>> read, CancellationToken cancellationToken = default)
        {
            using var calendarLock = await _locks.CalendarsAsync(cancellationToken);
            await SetCalendar(calendarIds);
            try
            {
                return await read();
            }
            finally
            {
                await ResetCalendar();
            }
        }

        public async Task<Dictionary<string, string>> GetCalendars()
        {
            // not while a read has other calendars switched on
            using var calendarLock = await _locks.CalendarsAsync();
            await ReadCalendars();
            return CalendarChoices.ToRead(_getCalendarsResultModel, _storageService.IncludedGroupCalendarId);
        }

        public async Task<Dictionary<string, string>> GetAllCalendars()
        {
            await ReadCalendars();
            var calendars = new Dictionary<string, string>();
            if (_getCalendarsResultModel != null)
            {
                foreach (var calendar in _getCalendarsResultModel.own_calendars.Select(c => (c.id, c.title)).Concat(_getCalendarsResultModel.other_calendars.Select(c => (c.id, c.title))))
                    calendars[calendar.id] = calendar.title;
            }
            return calendars;
        }

        public async Task SetCalendar(string calendarId)
        {
            // what is on at this moment is what is put back, not what was on when the page was opened
            await ReadCalendarsToSwitch();
            //Deep copy calendar to allow reset
            var serialisedCalendar = JsonConvert.SerializeObject(_getCalendarsResultModel);
            var calendars = JsonConvert.DeserializeObject<GetCalendarsResultModel>(serialisedCalendar);

            foreach (var calendar in calendars.own_calendars)
            {
                calendar.selected = calendar.id == calendarId;
            }

            foreach (var calendar in calendars.other_calendars)
            {
                calendar.selected = false;
            }

            _switched = true;
            await _terrainAPIService.PutCalendarsAsync(GetUser(), calendars);
        }

        public async Task SetCalendar(string[] calendarIds)
        {
            // what is on at this moment is what is put back, not what was on when the page was opened
            await ReadCalendarsToSwitch();
            //Deep copy calendar to allow reset
            var serialisedCalendar = JsonConvert.SerializeObject(_getCalendarsResultModel);
            var calendars = JsonConvert.DeserializeObject<GetCalendarsResultModel>(serialisedCalendar);

            foreach (var calendar in calendars.own_calendars)
            {
                calendar.selected = calendarIds.Contains(calendar.id);
            }

            foreach (var calendar in calendars.other_calendars)
            {
                calendar.selected = calendarIds.Contains(calendar.id);
            }

            _switched = true;
            await _terrainAPIService.PutCalendarsAsync(GetUser(), calendars);
        }

        public async Task ResetCalendar()
        {
            await _terrainAPIService.PutCalendarsAsync(GetUser(), _getCalendarsResultModel);
            _switched = false;
        }

        public async Task<List<EventListModel>> GetEventsForDates(DateTime fromDate, DateTime toDate, string[] calendarIds, CancellationToken cancellationToken = default, Action<string>? progress = null)
        {
            TextInfo myTI = new CultureInfo("en-AU", false).TextInfo;
            var listed = await ListedEventsAsync(calendarIds, fromDate.AddDays(-1), toDate, async () => (await WithCalendarsAsync(calendarIds,
                () => _terrainAPIService.GetEventsAsync(GetUser(), fromDate.AddDays(-1), toDate), cancellationToken))?.results);
            if (listed != null)
            {
                var getEventsResultModel = new GetEventsResultModel { results = listed.ToArray() };
                var eventList = new List<EventListModel>();
                // The list has no organisers, leads or assists, so each event is read for those. They are read a few at a time
                // instead of one after another, and come back in the order the events are listed.
                var eventsRead = 0;
                var eventDetails = await ReadsAtOnce.SelectAsync(getEventsResultModel.results, async e =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var detail = await _terrainAPIService.GetEventAsync(e.id);
                    progress?.Invoke($"{e.title} ({Interlocked.Increment(ref eventsRead)} of {getEventsResultModel.results.Length})");
                    return detail;
                });
                foreach (var (eventResult, getEventResultModel) in getEventsResultModel.results.Zip(eventDetails))
                {
                    var leads = getEventResultModel.attendance.leader_members.Select(a => string.Concat(a.first_name, " ", a.last_name.AsSpan(0, 1)));
                    var leadNames = string.Join(", ", leads);
                    var assists = getEventResultModel.attendance.assistant_members.Select(a => string.Concat(a.first_name, " ", a.last_name.AsSpan(0, 1)));
                    var assistNames = string.Join(", ", assists);
                    var organisers = getEventResultModel.organisers.Select(a => string.Concat(a.first_name, " ", a.last_name.AsSpan(0, 1)));
                    var organiserNames = string.Join(", ", organisers);
                    var eventScope = "";
                    switch (eventResult.invitee_type)
                    {
                        case "group":
                            eventScope = "Group";
                            break;
                        case "unit":
                            eventScope = "Unit";
                            break;
                        case "member":
                            eventScope = "Project";
                            break;
                        case "patrol":
                            eventScope = "Patrol";
                            break;
                        default:
                            eventScope = "Unit";
                            break;
                    }
                    eventList.Add(new EventListModel()
                    {
                        Id = eventResult.id,
                        EventName = eventResult.title,
                        StartDateTime = eventResult.start_datetime,
                        StartDateTimeDisplay = eventResult.start_datetime.ToString("dd/MM/yy HH:mm"),
                        EndDateTime = eventResult.end_datetime,
                        EndDateTimeDisplay = eventResult.end_datetime.ToString("dd/MM/yy HH:mm"),
                        StartFinishDisplay = eventResult.start_datetime.Date == eventResult.end_datetime.Date
                            ? $"{eventResult.start_datetime:h:mm tt} - {eventResult.end_datetime:h:mm tt}"
                            : $"{eventResult.start_datetime:ddd h:mm tt} - {eventResult.end_datetime:ddd h:mm tt}",
                        ChallengeArea = myTI.ToTitleCase(eventResult.challenge_area.Replace("_", " ").Replace("personal ", "")),
                        EventStatus = myTI.ToTitleCase(eventResult.status),
                        EventScope = eventScope,
                        EventDisplay = $"{eventResult.title} {eventResult.start_datetime.ToShortDateString()}",
                        Organiser = organiserNames,
                        Lead = leadNames,
                        Assist = assistNames,
                        Location = getEventResultModel?.location ?? ""
                    });

                }
                return eventList;
            }
            return new List<EventListModel>();
        }

        // The unit's events between two days, as Terrain returns them for the calendars currently selected on the account and the group's
        public async Task<List<AwardEventChoice>> GetEventChoices(DateTime fromDate, DateTime toDate, string unitId)
        {
            var listed = await ListedEventsAsync(null, fromDate.Date.AddDays(-1), toDate.Date.AddDays(1), async () =>
                (await ReadSelectedAndGroupAsync(fromDate.Date.AddDays(-1), toDate.Date.AddDays(1)))?.results);
            return AwardEventChoice.ForUnit(listed?.ToArray() ?? new Event[0], unitId);
        }

        // Reads the events on the calendars switched on in Terrain, with the group's switched on for the read when it is off
        private async Task<GetEventsResultModel?> ReadSelectedAndGroupAsync(DateTime from, DateTime to)
        {
            // not while another read has other calendars switched on
            using var calendarLock = await _locks.CalendarsAsync();
            var groupId = _storageService.IncludedGroupCalendarId;
            // when Terrain does not say what is on, nothing could be put back, so the events are read with the calendars as they are
            var withGroup = groupId != null && await ReadCalendars() ? BadgeStoreCalendars.WithGroupCalendarOn(_getCalendarsResultModel, groupId) : null;
            if (withGroup == null)
            {
                return await _terrainAPIService.GetEventsAsync(GetUser(), from, to);
            }

            _switched = true;
            try
            {
                await _terrainAPIService.PutCalendarsAsync(GetUser(), withGroup);
                return await _terrainAPIService.GetEventsAsync(GetUser(), from, to);
            }
            finally
            {
                await ResetCalendar();
            }
        }

        public async Task<HashSet<string>> GetAttendedMemberIds(string eventId)
        {
            return AwardEventChoice.Attended(await _terrainAPIService.GetEventAsync(eventId));
        }

        // Unit-wide and group-wide events invite everyone in the units given (the units the sheet is for); patrol and member
        // events already name exactly who's invited, so the units don't apply to them.
        public async Task<List<MemberListModel>> GetInviteesForEvent(string eventId, IEnumerable<string> unitIds)
        {
            List<MemberListModel> members = new List<MemberListModel>();
            var getEventResultModel = await _terrainAPIService.GetEventAsync(eventId);
            if (getEventResultModel != null && getEventResultModel.invitees.Length != 0)
            {
                var inviteeType = getEventResultModel.invitees[0].invitee_type;
                if (inviteeType != "patrol" && inviteeType != "member")
                {
                    members = await GetMembersForUnits(unitIds);
                }
                if (inviteeType == "patrol")
                {
                    members = await _memberService.GetMembersForPatrol(getEventResultModel.invitees[0].invitee_id, getEventResultModel.invitees[0].invitee_name);
                }
                if (inviteeType == "member")
                {
                    for (int i = 0; i < getEventResultModel.invitees.Count(); i++)
                    {
                        int isAdultLeader = getEventResultModel.organiser.id == getEventResultModel.invitees[i].invitee_id ? 1 : 0;
                        MemberListModel memberListModel = new MemberListModel
                        {
                            id = getEventResultModel.invitees[i].invitee_id,
                            member_number = getEventResultModel.invitees[i].member_number,
                            first_name = getEventResultModel.invitees[i].first_name,
                            last_name = getEventResultModel.invitees[i].last_name,
                            isAdultLeader = isAdultLeader
                        };
                        members.Add(memberListModel);
                    }
                }
            }
            return members;
        }

        // Everyone in the units given, in the order given
        public async Task<List<MemberListModel>> GetMembersForUnits(IEnumerable<string> unitIds)
        {
            var members = new List<MemberListModel>();
            var unitSections = _storageService.UnitSections ?? new Dictionary<string, string>();
            foreach (var unitId in unitIds)
            {
                // copies, so the section is not written onto the unit's cached member list
                var unitMembers = (await _memberService.GetMembersIfAllowedAsync(unitId)).Select(m => m.Clone()).ToList();
                foreach (var unitMember in unitMembers)
                {
                    unitMember.section = unitSections.GetValueOrDefault(unitId, "");
                }
                members.AddRange(unitMembers);
            }

            // A leader who belongs to several of the units is listed once
            return members.GroupBy(m => m.id).Select(g => g.First()).ToList();
        }

        public async Task<EventListModel> GetAttendanceForEvent(string eventId)
        {
            var eventListModel = new EventListModel();
            var getEventResultModel = await _terrainAPIService.GetEventAsync(eventId);
            var eventAttendance = new List<EventAttendance>();
            var members = await _memberService.GetMembersAsync(_storageService.UnitId);
            foreach (var member in members)
            {
                eventAttendance.Add(new EventAttendance
                {
                    id = member.id,
                    first_name = member.first_name,
                    last_name = member.last_name,
                    member_number = member.member_number,
                    patrol_name = member.patrol_name,
                    isAdultMember = member.isAdultLeader == 1,
                    attended = false,
                    pal = ""
                });
            }

            eventListModel.Id = eventId;
            eventListModel.EventName = getEventResultModel?.title ?? "Event not found";
            eventListModel.StartDateTime = getEventResultModel?.start_datetime ?? DateTime.Now;
            eventListModel.EndDateTime = getEventResultModel?.end_datetime ?? DateTime.Now;
            eventListModel.EventDisplay = $"{eventListModel.EventName} {eventListModel.EventDate}";
            eventListModel.attendees = eventAttendance;

            var attendance = UnitAttendance.Of(getEventResultModel, members);
            if (attendance != null && (attendance.attendee_members != null || attendance.participant_members != null))
            {
                foreach (var attended in attendance.attendee_members)
                {
                    if (eventAttendance.Any(a => a.member_number == attended.member_number))
                    {
                        eventAttendance.Where(a => a.member_number == attended.member_number).Single().attended = true;
                        eventAttendance.Where(a => a.member_number == attended.member_number).Single().pal = "Y";
                    }
                    else
                    {
                        // Load out of unit members
                        eventAttendance.Add(new EventAttendance
                        {
                            id = attended.id,
                            first_name = attended.first_name,
                            last_name = attended.last_name,
                            member_number = attended.member_number,
                            patrol_name = "",
                            isAdultMember = false,
                            attended = true,
                            pal = "Y"
                        });
                    }
                }
                foreach (var attended in attendance.participant_members)
                {
                    if (eventAttendance.Any(a => a.member_number == attended.member_number))
                    {
                        eventAttendance.Where(a => a.member_number == attended.member_number).Single().pal = "P";
                    }
                    else
                    {
                        // for older events participant_members seems to be used, not attendee_members
                        // Load out of unit members
                        eventAttendance.Add(new EventAttendance
                        {
                            id = attended.id,
                            first_name = attended.first_name,
                            last_name = attended.last_name,
                            member_number = attended.member_number,
                            patrol_name = "",
                            isAdultMember = false,
                            attended = true,
                            pal = "P"
                        });
                    }
                }
                foreach (var assisted in attendance.assistant_members)
                {
                    if (eventAttendance.Any(a => a.member_number == assisted.member_number))
                    {
                        eventAttendance.Where(a => a.member_number == assisted.member_number).Single().pal = "A";
                    }
                }
                foreach (var lead in attendance.leader_members)
                {
                    if (eventAttendance.Any(a => a.member_number == lead.member_number))
                    {
                        eventAttendance.Where(a => a.member_number == lead.member_number).Single().pal = "L";
                    }
                }
                eventListModel.attendees = eventAttendance;
                return eventListModel;
            }

            return eventListModel;
        }

        // The activities the unit's youth have proposed in Terrain, or null when they could not be read, with how many times each has
        // been proposed and run before (from the given date, or all of them). The runs come from the events on the unit's own calendar, which is switched on in
        // Terrain for the read and put back as it was, and are left unknown if those events could not be read.
        public async Task<List<ProposedActivityModel>?> GetProposedActivities(DateTime? since = null)
        {
            if (string.IsNullOrEmpty(_storageService.UnitId))
                return new List<ProposedActivityModel>();
            var proposals = await _terrainAPIService.GetProposedActivitiesAsync(_storageService.UnitId);
            if (proposals == null)
                return null;

            var now = DateTime.Now;
            var from = since != null && since.Value > EarliestEventDate ? since.Value : EarliestEventDate;
            var events = proposals.Count == 0 ? null : await GetUnitEventsAsync(_storageService.UnitId, from, now);
            ProposedActivities.AddHistory(proposals, events?.results?.Where(e => !string.IsNullOrWhiteSpace(e.title)).Select(e => (e.title, e.start_datetime)), now);
            return proposals;
        }

        // The unit's events, whichever calendars happen to be on in Terrain: the unit's calendar (a unit's calendar has the unit's id) is the only one
        // switched on while they are read, and the calendars are put back as they were
        private async Task<GetEventsResultModel?> GetUnitEventsAsync(string unitId, DateTime from, DateTime to)
        {
            var listed = await ListedEventsAsync(new[] { unitId }, from, to, async () => (await WithCalendarsAsync(new[] { unitId },
                () => _terrainAPIService.GetEventsAsync(GetUser(), from, to)))?.results);
            return listed == null ? null : new GetEventsResultModel { results = listed.ToArray() };
        }

        // Terrain's events API does not take a minimum date, so "all of the unit's history" starts well before Terrain existed
        private static readonly DateTime EarliestEventDate = new DateTime(2015, 1, 1);

        public async Task<List<ProgramIdeaItemModel>?> GetProgramIdeas(DateTime fromDate, DateTime? highlightFromDate, string[] selectedCalendars)
        {
            TextInfo myTI = new CultureInfo("en-AU", false).TextInfo;
            // Matches GetEventsForDates' own fromDate.AddDays(-1) above - without the day of buffer,
            // an event right at the lookback boundary can be silently excluded.
            var listedEvents = await ListedEventsAsync(selectedCalendars, fromDate.AddDays(-1), DateTime.Now, async () => (await WithCalendarsAsync(selectedCalendars,
                () => _terrainAPIService.GetEventsAsync(GetUser(), fromDate.AddDays(-1), DateTime.Now)))?.results);
            var getEventsResultModel = listedEvents == null ? null : new GetEventsResultModel { results = listedEvents.ToArray() };

            // null (not an empty list) distinguishes "the request failed" from "genuinely no matches",
            // since TerrainAPIService swallows request failures and returns a null result model.
            if (getEventsResultModel == null || getEventsResultModel.results == null)
            {
                return null;
            }

            // Only the four SIA challenge areas get a sheet/section in the report (matching the other
            // reports' convention) - filtering here too keeps the on-page list consistent with what
            // actually ends up in the exported file, rather than showing items that then vanish on export.
            var knownChallengeAreas = new[] { "community", "creative", "outdoors", "personal_growth" };

            var ideas = new List<ProgramIdeaItemModel>();
            var grouped = getEventsResultModel.results
                .Where(e => !string.IsNullOrWhiteSpace(e.title) && knownChallengeAreas.Contains(e.challenge_area))
                .GroupBy(e => new { Name = e.title.Trim().ToLowerInvariant(), e.challenge_area });
            foreach (var group in grouped)
            {
                var lastRunEvent = group.OrderByDescending(e => e.start_datetime).First();
                ideas.Add(new ProgramIdeaItemModel
                {
                    ActivityName = lastRunEvent.title.Trim(),
                    ChallengeArea = myTI.ToTitleCase((group.Key.challenge_area ?? "").Replace("_", " ")),
                    LastRunDate = lastRunEvent.start_datetime,
                    TimesRun = group.Count(),
                    Highlight = highlightFromDate.HasValue && lastRunEvent.start_datetime >= highlightFromDate.Value
                });
            }
            return ideas.OrderBy(i => i.ChallengeArea).ThenBy(i => i.ActivityName).ToList();
        }

        public async Task<AttendanceReportModel> GenerateAttendanceReportData(DateTime fromDate, DateTime toDate, string[] selectedCalendars)
        {
            var attendanceReport = new AttendanceReportModel();
            var attendanceReportItems = new List<AttendanceReportItemModel>();
            var programEvents = await GetEventsForDates(fromDate, toDate, selectedCalendars);
            foreach (var programEvent in programEvents.OrderBy(pe => pe.StartDateTime))
            {
                var eventListModel = await GetAttendanceForEvent(programEvent.Id);
                programEvent.attendees = eventListModel.attendees;
                foreach (var attendee in programEvent.attendees)
                {
                    attendanceReportItems.Add(new AttendanceReportItemModel
                    {
                        MemberId = attendee.id,
                        MemberName = $"{attendee.first_name} {attendee.last_name}",
                        MemberFirstName = attendee.first_name,
                        MemberLastName = attendee.last_name,
                        EventName = programEvent.EventName,
                        EventChallengeArea = programEvent.ChallengeArea,
                        EventStartDate = programEvent.StartDateTime,
                        EventNameDisplay = $"{programEvent.EventName} {programEvent.EventDate}",
                        Attended = attendee.attended ? 1 : 0,
                        IsAdultMember = attendee.isAdultMember ? 1 : 0,
                        EventStatus = programEvent.EventStatus,
                        Pal = attendee.pal
                    });
                }
            }
            attendanceReport.attendanceReportItems = attendanceReportItems;

            var memberSummaries = new List<AttendanceReportMemberSummaryModel>();
            var attendanceReportItemsGroupedByMember = attendanceReportItems.GroupBy(a => a.MemberId);
            var totalEvents = attendanceReportItems.DistinctBy(i => i.EventNameDisplay).Where(ma => ma.EventStartDate <= DateTime.Now).Count();
            foreach (var memberAttendance in attendanceReportItemsGroupedByMember)
            {
                var attendedCount = memberAttendance.Where(ma => ma.EventStartDate <= DateTime.Now).Sum(ma => ma.Attended);
                memberSummaries.Add(new AttendanceReportMemberSummaryModel
                {
                    MemberId = memberAttendance.Key,
                    MemberName = memberAttendance.FirstOrDefault()?.MemberName ?? "",
                    IsAdultMember = memberAttendance.FirstOrDefault()?.IsAdultMember ?? 0,
                    AttendanceCount = attendedCount,
                    TotalEvents = totalEvents
                });
            }

            foreach (var attendanceItem in attendanceReportItems)
            {
                var attendanceCount = memberSummaries.Where(ms => ms.MemberId == attendanceItem.MemberId).FirstOrDefault()?.AttendanceCount ?? 0;
                var attendanceRate = totalEvents == 0 ? 0 : (decimal)attendanceCount / totalEvents * 100m;
                attendanceItem.MemberNameAndRate = $"{attendanceItem.MemberName} ({Math.Round(attendanceRate, 0)}%)";
            }

            var challengeAreaSummaries = new List<AttendanceReportChallengeAreaSummaryModel>();
            var programEventsGroupedByChallengeArea = programEvents.GroupBy(a => a.ChallengeArea);
            foreach (var challengeArea in programEventsGroupedByChallengeArea)
            {
                challengeAreaSummaries.Add(new AttendanceReportChallengeAreaSummaryModel
                {
                    ChallengeArea = challengeArea.Key,
                    EventCount = challengeArea.Count(),
                    TotalEvents = programEvents.Count()
                });
            }
            attendanceReport.attendanceReportChallengeAreaSummaries = challengeAreaSummaries;

            return attendanceReport;
        }


    }
}
