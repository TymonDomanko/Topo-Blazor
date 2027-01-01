using Topo.Model;
using Topo.Model.Cache;
using Topo.Model.Login;
using Topo.Model.Members;
using Topo.Model.Program;
using Topo.Model.ProgramBuilder;
using Topo.Model.UnitReport;

namespace Topo.Services
{
    public interface IProgramBuilderService
    {
        // The unit's patrols and the leaders who can be put in charge
        public Task<(List<string> Patrols, List<TerrainLeader> Leaders)> GetPeople(string unitId);
        // The day of the week the section meets and the times it usually starts and ends, from the last few months of the unit's calendar; null when
        // there is no calendar for the unit
        public Task<ProgramUsual?> FindUsual(string unitId);
        // The activities Terrain has on the unit's calendar between the dates, in full, and those on its group's calendar when asked for; null when
        // there is no calendar named after the unit
        public Task<ProgramTerrainEvents?> GetTerrainEvents(string unitId, DateTime from, DateTime to, bool withGroup, Action<string>? progress = null, CancellationToken cancellationToken = default);
        // The activities the unit's youth have proposed in Terrain, to be offered as ideas; null when Terrain could not be read
        public Task<List<ProposedActivityModel>?> GetProposals(string unitId);
        // What adding the program to the unit's calendar in Terrain would do, from what Terrain has now; nothing is sent
        // Cancels an activity in Terrain, on the calendar of the unit given (none for the group's); what Terrain answered, and what was done about the
        // leader's unit councils
        public Task<(TerrainWriteResult Result, string CouncilNote)> DeleteEvent(string eventId, string unitId);
        public Task<ProgramPushPlan> PreparePush(ProgramDraft draft, TerrainContext context, Action<string>? progress = null, CancellationToken cancellationToken = default);
        // Adds what the plan says, one at a time, then looks for each in Terrain and keeps its id on the program's row
        public Task<ProgramPushResult> Push(ProgramPushPlan plan, ProgramDraft draft, TerrainContext context, Action<string>? progress = null, CancellationToken cancellationToken = default);
    }

    public class ProgramBuilderService : IProgramBuilderService
    {
        // How far back to look to find the section night
        private const int FindDays = 150;

        private readonly StorageService _storageService;
        private readonly IMembersService _membersService;
        private readonly ITerrainAPIService _terrainAPIService;
        private readonly IProgramService _programService;
        private readonly IUnitReportService _unitReportService;
        private readonly IUnitCouncilService _unitCouncilService;

        public ProgramBuilderService(StorageService storageService, IMembersService membersService, ITerrainAPIService terrainAPIService, IProgramService programService, IUnitReportService unitReportService, IUnitCouncilService unitCouncilService)
        {
            _storageService = storageService;
            _membersService = membersService;
            _terrainAPIService = terrainAPIService;
            _programService = programService;
            _unitReportService = unitReportService;
            _unitCouncilService = unitCouncilService;
        }

        public async Task<(List<string> Patrols, List<TerrainLeader> Leaders)> GetPeople(string unitId)
        {
            var members = await _membersService.GetMembersAsync(unitId);
            var leaders = UnitReportBuilder.LeadersOf(members)
                .Select(m => new TerrainLeader { Id = m.id, FirstName = m.first_name.Trim(), LastName = m.last_name.Trim(), MemberNumber = m.member_number, PatrolName = m.patrol_name })
                .OrderBy(l => l.FirstName, StringComparer.OrdinalIgnoreCase).ToList();
            return (ProgramPlanner.PatrolsOf(members), leaders);
        }

        public async Task<ProgramUsual?> FindUsual(string unitId)
        {
            using var calendarLock = await _programService.LockCalendarsAsync();
            var calendar = CalendarFor(unitId, await _programService.GetAllCalendars());
            if (calendar == null)
            {
                return null;
            }

            await _programService.SetCalendar(new[] { calendar });
            try
            {
                var events = await _terrainAPIService.GetEventsAsync(UserId(), DateTime.Today.AddDays(-FindDays), DateTime.Today);
                return ProgramUsual.Find(events?.results ?? new Event[0]);
            }
            finally
            {
                await _programService.ResetCalendar();
            }
        }

        public async Task<ProgramTerrainEvents?> GetTerrainEvents(string unitId, DateTime from, DateTime to, bool withGroup, Action<string>? progress = null, CancellationToken cancellationToken = default)
        {
            var allCalendars = await _programService.GetAllCalendars();
            var calendar = CalendarFor(unitId, allCalendars);
            if (calendar == null)
            {
                return null;
            }

            // the group's calendar has the group's id
            var groupId = ProfileOf(unitId)?.group?.id ?? "";
            var groupRead = withGroup && groupId != "" && allCalendars.ContainsKey(groupId);
            var calendars = groupRead ? new[] { calendar, groupId } : new[] { calendar };
            var events = await _unitReportService.GetEventsForCalendars(from, to, calendars, cancellationToken, progress);
            // what is for the whole unit or group, not a patrol or a member's project
            return new ProgramTerrainEvents { Events = events.Where(e => e.Scope != "patrol" && e.Scope != "member").Select(e => e.Event).ToList(), GroupRead = groupRead };
        }

        public Task<List<ProposedActivityModel>?> GetProposals(string unitId) => _terrainAPIService.GetProposedActivitiesAsync(unitId);

        public async Task<(TerrainWriteResult Result, string CouncilNote)> DeleteEvent(string eventId, string unitId)
        {
            if (unitId == "")
            {
                return (await _terrainAPIService.DeleteEventAsync(eventId), "");
            }
            var result = new TerrainWriteResult();
            var visit = await _unitCouncilService.While(new[] { unitId }, async send => result = await send(unitId, () => _terrainAPIService.DeleteEventAsync(eventId)));
            return (result, visit.Note);
        }

        public async Task<ProgramPushPlan> PreparePush(ProgramDraft draft, TerrainContext context, Action<string>? progress = null, CancellationToken cancellationToken = default)
        {
            // what is changed is worked out from Terrain as it is now, whatever page asked
            using var live = CacheScope.Outside();
            progress?.Invoke("Reading Terrain");
            var terrain = await GetTerrainEvents(context.UnitId, draft.Start, draft.End, withGroup: true, progress, cancellationToken);
            if (terrain == null)
            {
                return new ProgramPushPlan { Error = "There is no calendar named after this unit in Terrain, so there is nothing to add the program to." };
            }
            var plan = ProgramPush.Build(draft, terrain.Events, context, DateTime.Now, terrain.GroupRead);
            var jointUnits = await ReadJointUnits(draft, context, progress, cancellationToken);
            ProgramJoint.AddTo(plan, draft, terrain.Events, context, jointUnits, DateTime.Now);

            // what is to be changed in Terrain is read in full, so that the change can be sent as the whole of the activity with only that different
            progress?.Invoke("Reading the activities to change");
            var candidates = plan.Updates.ToList();
            plan.Updates.Clear();
            var raws = await ReadsAtOnce.SelectAsync(candidates, item => _terrainAPIService.GetEventRawAsync(item.EventId));
            for (var i = 0; i < candidates.Count; i++)
            {
                var label = $"{candidates[i].Event.Row.Date:ddd d MMM} {candidates[i].Event.Title}" + (candidates[i].Calendar == "" ? "" : $" on {candidates[i].Calendar}");
                var body = raws[i] == "" ? null : ProgramPush.UpdateBody(raws[i], candidates[i].Event, candidates[i].Context ?? context, out var reason);
                if (body == null)
                {
                    plan.Skipped.Add((label, "differs in Terrain, but " + (raws[i] == "" ? "could not be read from Terrain, so it was not changed" : ProgramPushReason(raws[i], candidates[i].Event, candidates[i].Context ?? context))));
                    continue;
                }
                candidates[i].BodyJson = body;
                plan.Updates.Add(candidates[i]);
            }
            plan.Councils = await _unitCouncilService.NeededFor(plan.UnitsToChange(context.UnitId));
            return plan;
        }

        // The other units that anything in the program is joint with, with what is on the calendar of each. A leader here is only put down for a joint
        // activity there when they are a leader there as well.
        private async Task<List<JointUnit>> ReadJointUnits(ProgramDraft draft, TerrainContext context, Action<string>? progress, CancellationToken cancellationToken)
        {
            var units = new List<JointUnit>();
            var wanted = draft.NightEdits.Values.Concat(draft.Extras).Where(r => !r.ForGroup).SelectMany(r => r.Joint.Keys).Distinct().ToList();
            foreach (var unitId in wanted)
            {
                var profile = ProfileOf(unitId);
                if (profile == null || !UserRoles.CanWriteUnit(profile))
                {
                    continue;
                }
                var unit = new JointUnit { Context = new TerrainContext { UnitId = unitId, UnitName = profile.unit?.name ?? "", UserId = context.UserId, UserName = context.UserName } };
                units.Add(unit);
                try
                {
                    progress?.Invoke($"{unit.Context.UnitName}'s calendar");
                    unit.Context.Leaders = (await GetPeople(unitId)).Leaders.Where(l => context.Leaders.Any(mine => mine.Id == l.Id)).ToList();
                    unit.Events = (await GetTerrainEvents(unitId, draft.Start, draft.End, withGroup: false, progress, cancellationToken))?.Events;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // left as not read, which the plan says of each activity for it
                }
            }
            return units;
        }

        // Why an activity could not be made into a change
        private static string ProgramPushReason(string raw, TerrainEvent planned, TerrainContext context)
        {
            ProgramPush.UpdateBody(raw, planned, context, out var reason);
            return reason;
        }

        public async Task<ProgramPushResult> Push(ProgramPushPlan plan, ProgramDraft draft, TerrainContext context, Action<string>? progress = null, CancellationToken cancellationToken = default)
        {
            // what is changed is worked out from Terrain as it is now, whatever page asked
            using var live = CacheScope.Outside();
            // the new ones first, then the changes; and the other units' copies after everything for this unit, as they go only with it
            Task<TerrainWriteResult> Write(ProgramPushItem item) => item.Kind == ProgramPushKind.Update
                ? _terrainAPIService.UpdateEventAsync(item.EventId, item.BodyJson)
                : item.ChangesUnit(context.UnitId) == "" ? _terrainAPIService.CreateGroupActivityAsync(context.GroupId, item.Body)
                : _terrainAPIService.CreateUnitEventAsync(item.ChangesUnit(context.UnitId), item.Body);
            var result = new ProgramPushResult();
            var visit = await _unitCouncilService.While(plan.UnitsToChange(context.UnitId), async send =>
                result = await ProgramPush.Run(plan.Items.Concat(plan.Updates).OrderBy(i => i.JointUnitId != ""), item => send(item.ChangesUnit(context.UnitId), () => Write(item)), progress), progress);
            result.CouncilNote = visit.Note;
            result.CouncilWarning = visit.Warning != "";
            if (result.SentCount > 0)
            {
                progress?.Invoke("Checking Terrain");
                try
                {
                    var events = (await GetTerrainEvents(context.UnitId, draft.Start, draft.End, withGroup: true, null, cancellationToken))?.Events;
                    if (events != null)
                    {
                        ProgramPush.MatchCreated(result, events, plan.ExistingIds, draft);
                        ProgramPush.MatchUpdated(result, draft, events, context.CanEditGroup);
                    }
                    foreach (var unitId in result.Items.Where(i => i.JointUnitId != "" && i.Outcome == ProgramPushOutcome.Sent).Select(i => i.JointUnitId).Distinct().ToList())
                    {
                        var theirs = (await GetTerrainEvents(unitId, draft.Start, draft.End, withGroup: false, null, cancellationToken))?.Events;
                        if (theirs != null)
                        {
                            ProgramJoint.Match(result, unitId, theirs, plan.ExistingIds, draft);
                        }
                    }
                    if (events != null)
                    {
                        ProgramFill.MarkRead(draft, events);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // sent is sent; not being able to look for them just leaves them as sent
                }
            }
            return result;
        }

        // The unit's calendar, found among all the user has, whether or not they are switched on in Terrain. Reading it switches it on and the others off,
        // and puts them back as they were afterwards.
        private string? CalendarFor(string unitId, Dictionary<string, string> calendars) => CalendarMatcher.FindForUnit(CalendarMatcher.WithoutGroup(calendars, ProfileOf(unitId)?.group?.id), unitId, ProfileOf(unitId)?.unit?.name);

        private Profile? ProfileOf(string unitId) => _storageService.GetProfilesResult?.profiles?.FirstOrDefault(p => p.unit?.id == unitId);

        private string UserId() => _storageService.GetProfilesResult?.profiles?.FirstOrDefault()?.member?.id ?? "";
    }
}
