using Blazored.LocalStorage;
using Topo.Model.Login;
using Topo.Model.ProgramBuilder;

namespace Topo.Services
{
    public interface IUnitCouncilService
    {
        // The units, by name, whose council the signed-in leader would be put on to change their calendars
        public Task<List<string>> NeededFor(IEnumerable<string> unitIds);
        // Does the work with the leader on the councils of the units, and puts them back as they were however it ends. The work sends each change to a
        // unit's calendar through the function it is given.
        public Task<CouncilVisit> While(IEnumerable<string> unitIds, Func<Func<string, Func<Task<TerrainWriteResult>>, Task<TerrainWriteResult>>, Task> work, Action<string>? progress = null);
        // Takes the leader off a council that a page closed part way left them on; null when there was none
        public Task<CouncilVisit?> PutRightAsync();
    }

    public class UnitCouncilService : IUnitCouncilService
    {
        private const string Key = "ProgramBuilder_UnitCouncil";

        private readonly StorageService _storageService;
        private readonly ITerrainAPIService _terrainAPIService;
        private readonly ILocalStorageService _localStorage;
        private readonly UnitCouncilPass _pass;
        // one at a time, so that one is not taken off a council while another change still needs it
        private readonly SemaphoreSlim _oneAtATime = new SemaphoreSlim(1, 1);

        public UnitCouncilService(StorageService storageService, ITerrainAPIService terrainAPIService, ILocalStorageService localStorage)
        {
            _storageService = storageService;
            _terrainAPIService = terrainAPIService;
            _localStorage = localStorage;
            _pass = new UnitCouncilPass(
                async memberId => (await _terrainAPIService.GetMemberAsync(memberId))?.units,
                async (stay, on) =>
                {
                    var answer = await _terrainAPIService.PutUnitMemberAsync(stay.GroupId, stay.UnitId, stay.MemberId, stay.Duty, on);
                    return new TerrainWriteResult { StatusCode = answer.StatusCode, Body = answer.Body };
                },
                LoadAsync,
                async stays => await _localStorage.SetItemAsync(Key, stays),
                () => Task.Delay(1500));
        }

        private async Task<List<CouncilStay>> LoadAsync()
        {
            try
            {
                return await _localStorage.GetItemAsync<List<CouncilStay>>(Key) ?? new List<CouncilStay>();
            }
            catch (Exception)
            {
                // what can't be read back must not stop the leader being taken off what they were just put on
                return new List<CouncilStay>();
            }
        }

        public async Task<List<string>> NeededFor(IEnumerable<string> unitIds) =>
            MemberId == "" ? new List<string>() : (await _pass.Needed(MemberId, Units(unitIds))).Select(s => s.UnitName).ToList();

        public async Task<CouncilVisit> While(IEnumerable<string> unitIds, Func<Func<string, Func<Task<TerrainWriteResult>>, Task<TerrainWriteResult>>, Task> work, Action<string>? progress = null)
        {
            await _oneAtATime.WaitAsync();
            var visit = new CouncilVisit { MemberId = MemberId };
            try
            {
                try
                {
                    if (visit.MemberId != "")
                    {
                        progress?.Invoke("Checking your Unit Councils");
                        await _pass.Begin(visit, Units(unitIds));
                    }
                    await work((unitId, send) => _pass.Send(visit, unitId, send));
                }
                finally
                {
                    if (visit.Joined.Count > 0)
                    {
                        progress?.Invoke("Putting your Unit Councils back as they were");
                    }
                    await _pass.End(visit);
                }
            }
            finally
            {
                _oneAtATime.Release();
            }
            return visit;
        }

        public async Task<CouncilVisit?> PutRightAsync()
        {
            var visit = new CouncilVisit { MemberId = MemberId };
            if (visit.MemberId == "")
            {
                return null;
            }
            // another tab may be in the middle of a change, so a recent one is left until it can't be
            while (await _pass.LeftBehindIn(visit.MemberId, DateTime.UtcNow) is TimeSpan left)
            {
                if (left > TimeSpan.Zero)
                {
                    await Task.Delay(left);
                    continue;
                }
                await _oneAtATime.WaitAsync();
                try
                {
                    // signed out or in as someone else meanwhile
                    if (MemberId != visit.MemberId)
                    {
                        return null;
                    }
                    await _pass.End(visit);
                    return visit;
                }
                finally
                {
                    _oneAtATime.Release();
                }
            }
            return null;
        }

        private IEnumerable<CouncilUnit> Units(IEnumerable<string> unitIds) => unitIds.Distinct()
            .Select(id => (Id: id, Profile: _storageService.GetProfilesResult?.profiles?.FirstOrDefault(p => p.unit?.id == id)))
            .Where(u => u.Profile != null)
            .Select(u => new CouncilUnit { UnitId = u.Id, UnitName = u.Profile!.unit?.name ?? "the unit", GroupId = u.Profile.group?.id ?? "" });

        private string MemberId => _storageService.GetProfilesResult?.profiles?.FirstOrDefault()?.member?.id ?? "";
    }
}
