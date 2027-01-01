using Blazored.LocalStorage;
using System.Globalization;
using Topo.Model.Common;
using Topo.Model.Login;
using Topo.Model.Members;

namespace Topo.Services
{
    public interface IMembersService
    {
        // Throws a TerrainReadException when Terrain does not give them
        public Task<List<MemberListModel>> GetMembersAsync(string unitId);
        // For going through several units: one the person is not allowed to read is taken as having no one. Still throws when Terrain fails.
        public Task<List<MemberListModel>> GetMembersIfAllowedAsync(string unitId);
        // The unit's members for a leader; only the signed-in youth themselves for a Unit Council or plain youth
        public Task<List<MemberListModel>> GetMembersOrOnlyMeAsync(string unitId);
        public Task<List<MemberListModel>> GetMembersForPatrol(string patrolId, string patrolName);
        public void ClearMemberCache(string unitId);
        public Task<MemberListModel> GetMember(string unitId, string memberId);
        // How the unit's youth are named in reports: first name plus enough of the surname to tell people apart, or full names
        public Task<Dictionary<string, string>> GetDisplayNamesAsync(string unitId);
        public Task SetMemberGenderAsync(string unitId, string memberId, string gender);
    }

    public class MembersService : IMembersService
    {
        private readonly StorageService _storageService;
        private readonly ITerrainAPIService _terrainAPIService;
        private readonly ILocalStorageService _localStorageService;

        public MembersService(StorageService storageService, ITerrainAPIService terrainAPIService, ILocalStorageService localStorageService)
        {
            _storageService = storageService;
            _terrainAPIService = terrainAPIService;
            _localStorageService = localStorageService;
        }

        // Terrain has no gender field, so it's stored entirely in this browser's local storage,
        // keyed by unit. GetMembersAsync merges it back in whenever it fetches a fresh member list.
        private async Task<Dictionary<string, string>> GetMemberGendersAsync(string unitId)
        {
            var genders = await _localStorageService.GetItemAsync<Dictionary<string, string>>($"{unitId}_MemberGenders");
            return genders ?? new Dictionary<string, string>();
        }

        public async Task SetMemberGenderAsync(string unitId, string memberId, string gender)
        {
            var genders = await GetMemberGendersAsync(unitId);
            genders[memberId] = gender;
            await _localStorageService.SetItemAsync($"{unitId}_MemberGenders", genders);

            // Also patch the in-memory cache directly so the change shows immediately without
            // forcing a full re-fetch from Terrain just to pick up a value Terrain never had anyway.
            var cachedMembersList = _storageService.CachedMembers.Where(cm => cm.Key == unitId).FirstOrDefault().Value;
            var cachedMember = cachedMembersList?.Where(m => m.id == memberId).FirstOrDefault();
            if (cachedMember != null)
            {
                cachedMember.gender = gender;
            }
        }

        public void ClearMemberCache(string unitId)
        {
            var cachedMembersList = _storageService.CachedMembers.Where(cm => cm.Key == unitId).FirstOrDefault();
            _storageService.CachedMembers.Remove(cachedMembersList);
        }

        public async Task<List<MemberListModel>> GetMembersOrOnlyMeAsync(string unitId)
        {
            if (_storageService.IsLeader)
            {
                return await GetMembersAsync(unitId);
            }
            // a youth's own record doesn't need a unit
            if (string.IsNullOrEmpty(unitId))
            {
                return OwnRecordFromProfile();
            }
            List<MemberListModel> members;
            try
            {
                members = await GetMembersAsync(unitId);
            }
            catch (TerrainReadException)
            {
                return OwnRecordFromProfile();
            }

            // a Unit Council youth reads the whole unit, so keep their own full entry when it is there
            var ownId = _storageService.GetProfilesResult?.profiles?.FirstOrDefault()?.member?.id;
            var own = members.Where(m => m.id == ownId).ToList();
            if (own.Count > 0)
            {
                return own;
            }
            return OwnRecordFromProfile();
        }

        // The signed-in member, built from their own profile, for when the unit's members can't be read
        private List<MemberListModel> OwnRecordFromProfile()
        {
            var memberList = new List<MemberListModel>();
            if (_storageService.GetProfilesResult != null && _storageService.GetProfilesResult.profiles != null && _storageService.GetProfilesResult.profiles.Length > 0)
            {
                var usernameSplit = _storageService.GetProfilesResult.username.Split("-");
                var profile = _storageService.GetProfilesResult.profiles[0];
                var (firstName, lastName) = ProfileName.Split(profile.member.name);
                memberList.Add(
                        new MemberListModel
                        {
                            id = profile.member.id,
                            member_number = usernameSplit.Length > 1 ? usernameSplit[1] : "",
                            first_name = firstName,
                            last_name = lastName,
                            isAdultLeader = 0
                        });
            }
            return memberList;
        }

        public async Task<List<MemberListModel>> GetMembersAsync(string unitId)
        {
            // a page reading through the data cache gets the members from that (worked out once for each load), not the list this session already holds
            var scope = Topo.Model.Cache.CacheScope.Current;
            if (scope != null && scope.Worked.TryGetValue($"members:{unitId}", out var worked))
            {
                return (List<MemberListModel>)worked;
            }
            var cachedMembersList = _storageService.CachedMembers.Where(cm => cm.Key == unitId).FirstOrDefault().Value;
            if (cachedMembersList != null && scope == null)
            {
                return cachedMembersList;
            }

            var memberList = new List<MemberListModel>();
            if (_storageService.IsPlainYouth)
            {
                // Terrain does not give a youth their unit's members, so it is not asked
                memberList = OwnRecordFromProfile();
            }
            else
            {
                var getMembersResultModel = await _terrainAPIService.GetMembersAsync(unitId ?? "");
                if (getMembersResultModel != null && getMembersResultModel.results != null)
                {
                    var genders = await GetMemberGendersAsync(unitId);
                    memberList = getMembersResultModel.results
                        .Select(m => new MemberListModel
                        {
                            id = m.id,
                            member_number = m.member_number,
                            first_name = m.first_name,
                            last_name = m.last_name,
                            age = GetAgeFromBirthdate(m.date_of_birth),
                            unit_council = m.unit.unit_council,
                            patrol_name = m.patrol == null ? "" : m.patrol.name,
                            patrol_duty = GetPatrolDuty(m.unit.duty, m.patrol?.duty ?? ""),
                            patrol_order = GetPatrolOrder(m.unit.duty, m.patrol?.duty ?? ""),
                            isAdultLeader = m.unit.duty == "adult_leader" ? 1 : 0,
                            status = m.status,
                            isEligibleJamboree = GetJamboreeEligibilityFromBirthdate(m.date_of_birth),
                            gender = genders.TryGetValue(m.id, out var storedGender) ? storedGender : ""
                        })
                        .ToList();
                    // a list read through the data cache may be a day or more old, so it is not kept for the rest of the session
                    if (scope == null)
                    {
                        _storageService.CachedMembers.Add(new KeyValuePair<string, List<MemberListModel>>(unitId, memberList));
                    }
                }
            }
            if (scope != null)
            {
                scope.Worked[$"members:{unitId}"] = memberList;
            }
            return memberList;
        }

        public async Task<List<MemberListModel>> GetMembersIfAllowedAsync(string unitId)
        {
            try
            {
                return await GetMembersAsync(unitId);
            }
            catch (TerrainReadException ex) when (ex.Refused)
            {
                return new List<MemberListModel>();
            }
        }

        public async Task<List<MemberListModel>> GetMembersForPatrol(string patrolId, string patrolName)
        {
            var getMembersResultModel = await _terrainAPIService.GetMembersForPatrolAsync(patrolId ?? "");
            var memberList = new List<MemberListModel>();
            if (getMembersResultModel != null && getMembersResultModel.results != null)
            {
                memberList = getMembersResultModel.results
                    .Select(m => new MemberListModel
                    {
                        id = m.id,
                        member_number = m.member_number,
                        first_name = m.first_name,
                        last_name = m.last_name,
                        patrol_name = patrolName,
                        patrol_order = 3,
                        isAdultLeader = 0,
                        status = m.status
                    })
                    .ToList();
            }
            return memberList;
        }

        public async Task<MemberListModel> GetMember(string unitId, string memberId)
        {
            var members = await GetMembersAsync(unitId);
            var member = members.Where(m => m.id == memberId).FirstOrDefault();
            return member ?? new MemberListModel();
        }

        public async Task<Dictionary<string, string>> GetDisplayNamesAsync(string unitId)
        {
            var members = await GetMembersAsync(unitId);
            return SignInSheetLayout.GetDisplayNames(members.Where(m => m.isAdultLeader == 0), _storageService.UseFullNames);
        }

        private string GetAgeFromBirthdate(string dateOfBirth)
        {
            var birthday = DateTime.ParseExact(dateOfBirth, "yyyy-MM-dd", CultureInfo.InvariantCulture); // Date in AU format
            DateTime now = DateTime.Today;
            int months = now.Month - birthday.Month;
            int years = now.Year - birthday.Year;

            if (now.Day < birthday.Day)
            {
                months--;
            }

            if (months < 0)
            {
                years--;
                months += 12;
            }
            return $"{years}y {months}m";
        }

        private bool GetJamboreeEligibilityFromBirthdate(string dateOfBirth)
        {
            var birthday = DateTime.ParseExact(dateOfBirth, "yyyy-MM-dd", CultureInfo.InvariantCulture); // Date in AU format
            var scoutMaxCutOffDate = new DateTime(2010, 1, 6);
            var scoutMinCutOffDate = new DateTime(2014, 1, 6);
            var venturerMaxCutOffDate = new DateTime(2008, 1, 6);
            if (birthday > scoutMaxCutOffDate && birthday < scoutMinCutOffDate)
            {
                return true ;
            }
            if (birthday > venturerMaxCutOffDate && birthday < scoutMaxCutOffDate)
            {
                return true;
            }
            return false;
        }

        private string GetPatrolDuty(string unitDuty, string patrolDuty)
        {
            if (unitDuty == "adult_leader")
                return "SL";
            if (unitDuty == "unit_leader")
                return "UL";
            if (patrolDuty == "assistant_patrol_leader")
                return "APL";
            if (patrolDuty == "patrol_leader")
                return "PL";
            return "";
        }

        private int GetPatrolOrder(string unitDuty, string patrolDuty)
        {
            if (unitDuty == "unit_leader")
                return 0;
            if (patrolDuty == "assistant_patrol_leader")
                return 2;
            if (patrolDuty == "patrol_leader")
                return 1;
            return 3;
        }


    }
}
