using Topo.Model.Login;

namespace Topo.Model.ProgramBuilder
{
    // A unit whose calendar is to be changed, which Terrain allows only to those on its unit council
    public class CouncilUnit
    {
        public string UnitId { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public string GroupId { get; set; } = string.Empty;
    }

    // A unit council the leader was put on by Topo and is still to be taken off. Kept in the browser from before they are put on until they are off,
    // so that it is put right even if the page is closed part way.
    public class CouncilStay : CouncilUnit
    {
        public string MemberId { get; set; } = string.Empty;
        public string Duty { get; set; } = string.Empty;
        public DateTime SinceUtc { get; set; }
    }

    public class CouncilVisit
    {
        public string MemberId { get; set; } = string.Empty;
        // Those Topo has put the leader on for this
        public List<CouncilStay> Joined { get; } = new List<CouncilStay>();
        // Those it tried to, without hearing back, so they may be on it
        public List<CouncilStay> Unsure { get; } = new List<CouncilStay>();
        // Why the leader could not be put on a unit's council, by unit
        public Dictionary<string, string> Refused { get; } = new Dictionary<string, string>();
        public List<string> Left { get; } = new List<string>();
        public List<string> StillOn { get; } = new List<string>();

        public string Note
        {
            get
            {
                var notes = new List<string>();
                if (Left.Count > 0)
                {
                    notes.Add($"You were put on the Unit Council of {string.Join(" and ", Left)} for this, and have been taken off again.");
                }
                if (Warning != "")
                {
                    notes.Add(Warning);
                }
                return string.Join(" ", notes);
            }
        }

        public string Warning => StillOn.Count == 0 ? ""
            : $"You may still be on the Unit Council of {string.Join(" and ", StillOn)}, as Terrain did not take you off it. Topo will try again when Program Builder is next opened, or you can untick it in Terrain.";
    }

    // Puts the signed-in leader on the unit councils that are needed for a change, and afterwards back as they were. The reads, writes and what is
    // kept in the browser are functions, so that it can be tried without Terrain.
    public class UnitCouncilPass
    {
        // A stay older than this was left behind by a page that was closed, and is not one that another tab is in the middle of
        public static readonly TimeSpan LeftBehindAfter = TimeSpan.FromMinutes(5);
        private const int Tries = 3;

        private readonly Func<string, Task<IEnumerable<MemberUnit>?>> _read;
        private readonly Func<CouncilStay, bool, Task<TerrainWriteResult>> _write;
        private readonly Func<Task<List<CouncilStay>>> _load;
        private readonly Func<List<CouncilStay>, Task> _save;
        private readonly Func<Task> _wait;

        public UnitCouncilPass(Func<string, Task<IEnumerable<MemberUnit>?>> read, Func<CouncilStay, bool, Task<TerrainWriteResult>> write,
            Func<Task<List<CouncilStay>>> load, Func<List<CouncilStay>, Task> save, Func<Task> wait)
        {
            _read = read;
            _write = write;
            _load = load;
            _save = save;
            _wait = wait;
        }

        // Which of the units the leader is in but not on the council of. None when that could not be read.
        public async Task<List<CouncilStay>> Needed(string memberId, IEnumerable<CouncilUnit> units)
        {
            var mine = await _read(memberId);
            return units.DistinctBy(u => u.UnitId)
                .Select(u => (Unit: u, Mine: mine?.FirstOrDefault(m => m.id == u.UnitId)))
                .Where(u => u.Mine != null && !u.Mine.unit_council && !string.IsNullOrEmpty(u.Mine.duty) && u.Unit.GroupId != "")
                .Select(u => new CouncilStay { MemberId = memberId, UnitId = u.Unit.UnitId, UnitName = u.Unit.UnitName, GroupId = u.Unit.GroupId, Duty = u.Mine!.duty!, SinceUtc = DateTime.UtcNow })
                .ToList();
        }

        // Every Begin is to be followed by an End, whatever happens between them
        public async Task Begin(CouncilVisit visit, IEnumerable<CouncilUnit> units)
        {
            foreach (var stay in await Needed(visit.MemberId, units))
            {
                // noted first, so that it is known of whatever happens next
                var kept = await _load();
                kept.RemoveAll(k => Same(k, stay));
                kept.Add(stay);
                await _save(kept);

                var answer = await _write(stay, true);
                if (answer.Success)
                {
                    visit.Joined.Add(stay);
                }
                else
                {
                    visit.Refused[stay.UnitId] = $"You are not on {stay.UnitName}'s Unit Council, and could not be put on it: {answer.Message}";
                    if (answer.StatusCode == 0 || answer.StatusCode >= 500)
                    {
                        visit.Unsure.Add(stay);
                    }
                }
            }
        }

        // Sends a change to a unit's calendar. Terrain may take a moment to act on the leader being on the council, so one it refuses is tried again.
        public async Task<TerrainWriteResult> Send(CouncilVisit visit, string unitId, Func<Task<TerrainWriteResult>> send)
        {
            var answer = await send();
            for (var tries = 1; tries < Tries && answer.NotAllowed && visit.Joined.Any(j => j.UnitId == unitId); tries++)
            {
                await _wait();
                answer = await send();
            }
            if (answer.NotAllowed && visit.Refused.TryGetValue(unitId, out var why))
            {
                answer.Reason = why;
            }
            return answer;
        }

        // Takes the leader off every council that Topo put them on, now or on a page that was closed before it could
        public async Task End(CouncilVisit visit)
        {
            var stays = (await _load()).Where(k => k.MemberId == visit.MemberId).ToList();
            var tried = visit.Joined.Concat(visit.Unsure).ToList();
            stays.AddRange(tried.Where(j => !stays.Any(k => Same(k, j))));
            if (stays.Count == 0)
            {
                return;
            }

            IEnumerable<MemberUnit>? mine = null;
            if (stays.Any(s => !tried.Any(j => Same(j, s))))
            {
                mine = await _read(visit.MemberId);
            }
            foreach (var stay in stays)
            {
                // one that Terrain said no to, or from before, may not need it. Writing it to a unit they have left would put them back in it.
                if (!tried.Any(j => Same(j, stay)) && mine != null)
                {
                    var now = mine.FirstOrDefault(m => m.id == stay.UnitId);
                    if (now == null || !now.unit_council)
                    {
                        await Forget(stay);
                        continue;
                    }
                    stay.Duty = string.IsNullOrEmpty(now.duty) ? stay.Duty : now.duty;
                }

                var answer = await _write(stay, false);
                for (var tries = 1; tries < Tries && !answer.Success; tries++)
                {
                    await _wait();
                    answer = await _write(stay, false);
                }
                if (answer.Success)
                {
                    if (!visit.Unsure.Any(u => Same(u, stay)))
                    {
                        visit.Left.Add(stay.UnitName);
                    }
                    await Forget(stay);
                }
                else
                {
                    visit.StillOn.Add(stay.UnitName);
                }
            }
        }

        // How long until what an earlier page left behind can be put right; null when there is nothing
        public async Task<TimeSpan?> LeftBehindIn(string memberId, DateTime nowUtc)
        {
            var stays = (await _load()).Where(k => k.MemberId == memberId).ToList();
            if (stays.Count == 0)
            {
                return null;
            }
            var left = stays.Max(s => s.SinceUtc) + LeftBehindAfter - nowUtc;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }

        private async Task Forget(CouncilStay stay)
        {
            try
            {
                var kept = await _load();
                kept.RemoveAll(k => Same(k, stay));
                await _save(kept);
            }
            catch (Exception)
            {
                // it is looked at again next time, and found to be off already
            }
        }

        private static bool Same(CouncilStay a, CouncilStay b) => a.MemberId == b.MemberId && a.UnitId == b.UnitId;
    }
}
