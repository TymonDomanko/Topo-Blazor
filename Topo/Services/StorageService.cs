using System.Data.SqlTypes;
using System.Reflection;
using Topo.Model.AdditionalAwards;
using Topo.Model.Login;
using Topo.Model.Members;
using Topo.Model.OAS;
using Topo.Model.Wallchart;

namespace Topo.Services
{
    public class StorageService
    {
        public event Action OnChange;
        public string ClientId { get; set; } = string.Empty;
        private bool _isAuthenticated;
        private UserRole _role = UserRole.Leader;
        private string _unitId = string.Empty;

        public bool IsAuthenticated
        {
            get { return _isAuthenticated; }
            set
            {
                if (_isAuthenticated != value)
                {
                    _isAuthenticated = value;
                    NotifyStateChanged();
                }
            }
        }
        private void NotifyStateChanged() => OnChange?.Invoke();
        // Starts every key in the data cache, so two people using one browser, or two groups, do not share what is kept
        public string CacheKeyPrefix => $"{GetProfilesResult?.profiles?.FirstOrDefault()?.member?.id}|{GroupId}";
        public AuthenticationResult? AuthenticationResult { get; set; }
        public DateTime TokenExpiry { get; set; }
        // Whether the person ticked "Remember Me", so their sign in, and what pages read, may stay in the browser after the tab is closed
        public bool IsRemembered { get; set; }
        public GetUserResultModel? GetUserResult { get; set; } = null;
        public GetProfilesResultModel? GetProfilesResult { get; set; }
        public string? MemberName { get; set; }
        public Dictionary<string, string> Groups { get; set; } = new Dictionary<string, string>();
        public string? GroupId { get; set; }
        public string? GroupName { get; set; }
        public string GroupNameDisplay
        {
            get
            {
                return string.IsNullOrEmpty(GroupName) ? "(No Group Selected)" : $"({GroupName})";
            }
        }
        public Dictionary<string, string> Units
        {
            get
            {
                return GetProfilesResult?.profiles?
                    .Where(p => p.unit != null)
                    .Where(p => p.group.name == (GroupName ?? ""))
                    .Where(p => p.member.name == (MemberName ?? ""))
                    .Select(p => p.unit)
                    .ToDictionary(u => u?.id?.ToString() ?? "", u => u?.name ?? "");
            }
        }

        // Unit id -> section (joey/cub/scout/venturer/rover), for grouping a group-wide member
        // list (e.g. a group event's sign in sheet) by section the way Terrain itself groups units.
        public Dictionary<string, string> UnitSections
        {
            get
            {
                return GetProfilesResult?.profiles?
                    .Where(p => p.unit != null)
                    .Where(p => p.group.name == (GroupName ?? ""))
                    .Where(p => p.member.name == (MemberName ?? ""))
                    .Select(p => p.unit)
                    .ToDictionary(u => u?.id?.ToString() ?? "", u => u?.section ?? "");
            }
        }
        public string UnitId
        {
            get
            {
                if (string.IsNullOrEmpty(_unitId) && Units.Count == 1)
                {
                    _unitId = Units.First().Key;
                }
                return _unitId;
            }
            set
            {
                _unitId = value;
            }
        }

        public string UnitName
        {
            get
            {
                if (Units != null)
                    return Units.Where(u => u.Key == UnitId).FirstOrDefault().Value;
                else
                    return string.Empty;
            }
        }
        public string Section
        {
            get
            {
                var profile = GetProfilesResult?.profiles?.Where(p => p.group != null && p.unit != null && p.unit.id == _unitId).Select(p => p).FirstOrDefault();
                if (profile == null)
                {
                    throw new IndexOutOfRangeException($"No unit found with id {_unitId}. You may not have permissions to this section");

                }
                else
                {
                    return profile.unit.section;
                }
            }
        }
        public List<KeyValuePair<string, List<MemberListModel>>> CachedMembers { get; set; } = new List<KeyValuePair<string, List<MemberListModel>>>();
        public Dictionary<string, string> GetCalendarsResult { get; set; } = new Dictionary<string, string>();
        public List<KeyValuePair<string, List<WallchartItemModel>>> CachedWallchartItems { get; set; } = new List<KeyValuePair<string, List<WallchartItemModel>>>();
        public List<OASTemplate> OASTemplates { get; set; } = new List<OASTemplate>();
        public List<OASStageListModel> OASStages { get; set; } = new List<OASStageListModel>();
        public List<AdditionalAwardSpecificationListModel> AdditionalAwardSpecifications { get; set; } = new List<AdditionalAwardSpecificationListModel>();
        public void Logout()
        {
            IsAuthenticated = false;
            GroupName = "";
            CachedMembers = new List<KeyValuePair<string, List<MemberListModel>>>();
            _unitId = "";
            GetProfilesResult = null;
            OwnUnits = null;
        }
        // What the signed-in person is to Topo, worked out from their Terrain profiles at sign in (see LoginService)
        public UserRole Role
        {
            get { return _role; }
            set
            {
                if (_role != value)
                {
                    _role = value;
                    NotifyStateChanged();
                }
            }
        }

        // The signed-in person's own units with their duty in each, as read at sign in; null when they couldn't be read
        public MemberUnit[]? OwnUnits { get; set; }

        public bool IsLeader => _role == UserRole.Leader;
        public bool IsUnitCouncilYouth => _role == UserRole.UnitCouncilYouth;
        public bool IsPlainYouth => _role == UserRole.PlainYouth;

        public bool UseFullNames { get; set; }

        // Chosen in Settings: pages that read events include the group calendar, even when it is switched off in Terrain
        public bool IncludeGroupCalendar { get; set; } = true;
        // The group calendar (which has the group's id) when it is to be included, otherwise null. A plain youth's calendars are never
        // switched, so theirs stay as Terrain has them.
        public string? IncludedGroupCalendarId => IncludeGroupCalendar && !IsPlainYouth && !string.IsNullOrEmpty(GroupId) ? GroupId : null;

        private bool _navMenuIconOnly;
        public bool NavMenuIconOnly
        {
            get { return _navMenuIconOnly; }
            set
            {
                if (_navMenuIconOnly != value)
                {
                    _navMenuIconOnly = value;
                    NotifyStateChanged();
                }
            }
        }

        public bool LogToQueue { get; set; }

        public string Version = "2026.11.18";
    }
}
