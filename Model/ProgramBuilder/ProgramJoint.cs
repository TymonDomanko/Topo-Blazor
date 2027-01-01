using Topo.Model.Program;

namespace Topo.Model.ProgramBuilder
{
    // Another unit that a night or activity is joint with, and what is on its calendar between the program's dates (null when it could not be read)
    public class JointUnit
    {
        public TerrainContext Context { get; set; } = new TerrainContext();
        public List<GetEventResultModel>? Events { get; set; }
    }

    // Joint nights: one night or activity on more than one unit's calendar. Terrain has no such thing, so each unit has an activity of its own, and
    // the program keeps which they are (ProgramRow.Joint) so that a change or a deletion is made to all of them.
    public static class ProgramJoint
    {
        // The activity as another unit has it: the same, without this unit's duty patrol, and led by those of its leaders who are leaders there too
        public static TerrainEvent ForUnit(TerrainEvent e, TerrainContext mine, TerrainContext theirs)
        {
            var ids = ProgramPush.Organisers(e, mine).Ids.Where(id => theirs.Leaders.Any(l => l.Id == id));
            return new TerrainEvent
            {
                Row = e.Row, Title = e.Title, Game = e.Game, DutyPatrol = "", Description = ProgramDescription.Compose(e.Game, ""), Location = e.Location,
                ChallengeArea = e.ChallengeArea, Leader = string.Join("/", ids.Select(id => theirs.Leaders.First(l => l.Id == id).FirstName)),
                ScoutMethod = e.ScoutMethod.ToList(), Start = e.Start, End = e.End
            };
        }

        // Adds to the plan what the other units' calendars need for the joint nights: a copy where there is none, and a change where one differs. A
        // copy goes only with an activity that this unit has in Terrain or is about to.
        public static void AddTo(ProgramPushPlan plan, ProgramDraft draft, IEnumerable<GetEventResultModel> inTerrain, TerrainContext mine, IEnumerable<JointUnit> units, DateTime now)
        {
            var own = inTerrain.Where(IsOn).ToList();
            var unitList = units.ToList();
            plan.ExistingIds.UnionWith(unitList.SelectMany(u => u.Events ?? new List<GetEventResultModel>()).Select(e => e.id));
            foreach (var planned in ProgramTerrain.Events(draft).Where(e => !e.Row.ForGroup && e.Row.Joint.Count > 0 && ProgramTerrain.IsInProgram(draft, e.Row.Date)))
            {
                var there = plan.Items.Concat(plan.Updates).Any(i => i.Event.Row.Id == planned.Row.Id) || (planned.Row.TerrainEventId != "" && own.Any(e => e.id == planned.Row.TerrainEventId));
                if (!there)
                {
                    continue;
                }
                var kept = ProgramGroup.Kept(draft, planned.Row);
                foreach (var (unitId, eventId) in planned.Row.Joint)
                {
                    var unit = unitList.FirstOrDefault(u => u.Context.UnitId == unitId);
                    var label = $"{planned.Row.Date:ddd d MMM} {planned.Title} on {unit?.Context.UnitName ?? "another unit"}'s calendar";
                    if (unit?.Events == null)
                    {
                        plan.Skipped.Add((label, unit == null ? "is for a unit you can't change now" : "could not be checked, as that calendar could not be read"));
                        continue;
                    }

                    var theirs = unit.Events.Where(IsOn).Where(e => !ProgramGroup.IsGroupEvent(e)).ToList();
                    var found = eventId == "" ? null : theirs.FirstOrDefault(e => e.id == eventId);
                    if (found == null && eventId != "")
                    {
                        kept.Joint.Remove(unitId);
                        plan.Skipped.Add((label, "is not there any more, so this is not a joint activity with them now; choose them again to add it"));
                        continue;
                    }
                    var sameDay = theirs.Where(e => Local(e.start_datetime).Date == planned.Row.Date.Date).ToList();
                    if (found == null)
                    {
                        // one of the same name that day is taken to be it, so that it is not added twice
                        found = sameDay.FirstOrDefault(e => string.Equals(e.title.Trim(), planned.Title, StringComparison.OrdinalIgnoreCase));
                        if (found != null)
                        {
                            kept.Joint[unitId] = found.id;
                        }
                    }

                    var copy = ForUnit(planned, mine, unit.Context);
                    var differences = found == null ? new List<string>() : ProgramTerrain.Differences(found, copy);
                    if (found != null && differences.Count == 0)
                    {
                        continue;
                    }
                    if (planned.Start < now)
                    {
                        plan.Skipped.Add((label, "is in the past; what has happened is recorded in Terrain"));
                        continue;
                    }
                    if (planned.ScoutMethod.Count == 0 && (found == null || found.review?.scout_method_elements?.Length == 0))
                    {
                        plan.Skipped.Add((label, "has no part of the Scout Method chosen; choose at least one for it"));
                        continue;
                    }
                    if (found == null)
                    {
                        foreach (var other in sameDay)
                        {
                            plan.Notes.Add($"{unit.Context.UnitName} already has {other.title.Trim()} on {planned.Row.Date:ddd d MMM}; it is left as it is.");
                        }
                        var organisers = ProgramPush.Organisers(copy, unit.Context).Ids;
                        // none of its leaders are leaders there, so it is put under the leader who adds it
                        if (organisers.Count == 0 && mine.UserId != "")
                        {
                            organisers.Add(mine.UserId);
                        }
                        plan.Items.Add(new ProgramPushItem
                        {
                            Event = copy, Context = unit.Context, JointUnitId = unitId, Calendar = $"{unit.Context.UnitName}'s calendar",
                            Summary = ProgramPush.Summary(copy), Body = ProgramPush.Body(copy, unit.Context, organisers)
                        });
                        continue;
                    }
                    if (!string.Equals(found.status, "planned", StringComparison.OrdinalIgnoreCase))
                    {
                        plan.Skipped.Add((label, $"differs ({string.Join("; ", differences)}), and is {found.status}, not planned; changes to it are made in Terrain"));
                        continue;
                    }
                    plan.Updates.Add(new ProgramPushItem
                    {
                        Kind = ProgramPushKind.Update, EventId = found.id, Event = copy, Context = unit.Context, JointUnitId = unitId, Calendar = $"{unit.Context.UnitName}'s calendar",
                        Differences = string.Join("; ", differences), Summary = $"{planned.Row.Date:ddd d MMM} {planned.Title}: {string.Join("; ", differences)}"
                    });
                }
            }
        }

        // Looks at another unit's calendar after a push: keeps the id of each copy added to it, and sees which changes it has
        public static void Match(ProgramPushResult result, string unitId, IEnumerable<GetEventResultModel> inTerrain, HashSet<string> existingIds, ProgramDraft draft)
        {
            var events = inTerrain.Where(IsOn).ToList();
            var fresh = events.Where(e => !existingIds.Contains(e.id) && !ProgramGroup.IsGroupEvent(e)).ToList();
            foreach (var item in result.Items.Where(i => i.JointUnitId == unitId && i.Outcome == ProgramPushOutcome.Sent))
            {
                if (item.Kind == ProgramPushKind.Update)
                {
                    var changed = events.FirstOrDefault(e => e.id == item.EventId);
                    if (changed != null && ProgramTerrain.Differences(changed, item.Event).Count == 0)
                    {
                        item.Outcome = ProgramPushOutcome.Updated;
                    }
                    else
                    {
                        item.Message = "sent, but Terrain still shows it differently";
                    }
                    continue;
                }
                var found = fresh.FirstOrDefault(e => Local(e.start_datetime).Date == item.Event.Row.Date.Date && string.Equals(e.title.Trim(), item.Event.Title, StringComparison.OrdinalIgnoreCase));
                if (found == null)
                {
                    item.Message = "sent, but not seen in Terrain's calendar yet";
                    continue;
                }
                fresh.Remove(found);
                ProgramGroup.Kept(draft, item.Event.Row).Joint[unitId] = found.id;
                item.Outcome = ProgramPushOutcome.Created;
            }
        }

        // A joint night made from another unit's program is one here too: the programs of the other units saved on this device say which of this
        // unit's activities they have copies of. A unit taken off here by hand is not put back.
        public static void LinkFrom(ProgramDraft draft, string unitId, IReadOnlyDictionary<string, ProgramDraft> others)
        {
            var mine = draft.NightEdits.Values.Concat(draft.Extras).Where(r => r.TerrainEventId != "" && !r.ForGroup).GroupBy(r => r.TerrainEventId).ToDictionary(g => g.Key, g => g.First());
            foreach (var (otherUnit, other) in others)
            {
                foreach (var row in other.NightEdits.Values.Concat(other.Extras).Where(r => r.TerrainEventId != ""))
                {
                    if (!row.Joint.TryGetValue(unitId, out var id) || id == "" || !mine.TryGetValue(id, out var here))
                    {
                        continue;
                    }
                    foreach (var (unit, eventId) in row.Joint.Where(j => j.Key != unitId).Append(new KeyValuePair<string, string>(otherUnit, row.TerrainEventId)))
                    {
                        if (eventId != "" && !here.NotJoint.Contains(unit))
                        {
                            here.Joint.TryAdd(unit, eventId);
                        }
                    }
                }
            }
        }

        private static bool IsOn(GetEventResultModel e) => !e.status.Contains("cancel", StringComparison.OrdinalIgnoreCase);

        private static DateTime Local(DateTime value) => value.Kind == DateTimeKind.Utc ? value.ToLocalTime() : value;
    }
}
