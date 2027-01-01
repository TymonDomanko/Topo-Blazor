using Newtonsoft.Json;
using System.Text;
using Topo.Model.Common;
using Topo.Model.Logbook;
using Topo.Model.Login;
using Topo.Model.Members;
using Topo.Model.PatrolPlanner;
using Topo.Model.Milestone;
using Topo.Model.OAS;
using Topo.Model.BadgeStore;
using Topo.Model.Program;
using Topo.Model.ProgramBuilder;
using Topo.Model.SIA;
using Topo.Model.AdditionalAwards;
using Topo.Model.Approvals;
using Topo.Model.Progress;
using Topo.Model.Wallchart;
using Topo.Model.History;
using ProgramWriteResult = Topo.Model.ProgramBuilder.TerrainWriteResult;
using PatrolWriteResult = Topo.Model.PatrolPlanner.TerrainWriteResult;
using Newtonsoft.Json.Linq;

namespace Topo.Services
{

    public interface ITerrainAPIService
    {
        public Task<AuthenticationResultModel?> LoginAsync(string? branch, string? username, string? password);
        public Task RefreshTokenAsync();
        // Ends the signed-in session at Terrain's sign-in service, so its refresh token is no use to anyone who finds it
        public Task RevokeTokenAsync();
        public Task<GetUserResultModel?> GetUserAsync();
        public Task<GetProfilesResultModel> GetProfilesAsync();
        // Throws a TerrainReadException when Terrain does not give the list, as GetUnitApprovals does
        public Task<GetMembersResultModel?> GetMembersAsync(string selectedUnitId);
        public Task<GetMemberResultModel?> GetMemberAsync(string memberId);
        public Task<GetMembersResultModel?> GetMembersForPatrolAsync(string patrolId);
        public Task<GetCalendarsResultModel?> GetCalendarsAsync(string userId);
        public Task PutCalendarsAsync(string userId, GetCalendarsResultModel putCalendarsResultModel);
        public Task<GetEventsResultModel?> GetEventsAsync(string userId, DateTime fromDate, DateTime toDate);
        public Task<GetEventResultModel?> GetEventAsync(string eventId);
        // Records additional awards (Camper, Walkabout and so on) in Terrain, the way its Record Achievements page does. Each item is a member, an award id
        // and the day awarded. Terrain adds a record each time and cannot be asked to remove one, so the caller checks for existing records first.
        public Task<TerrainCallResult> RecordAdditionalAwardsAsync(string unitId, IEnumerable<(string memberId, string awardId, DateTime awarded)> items);
        // Null when Terrain did not give them, which is not the same as there being none
        public Task<GetEventCommentsResultModel?> GetEventCommentsAsync(string eventId);
        public Task<GetEventsResultModel?> GetOrganisedEventsAsync(string userId);
        public Task<TerrainCallResult> CreateGroupEventAsync(string groupId, string eventJson);
        public Task<TerrainCallResult> PostEventCommentAsync(string eventId, string memberId, string text);
        public Task<TerrainCallResult> DeleteEventCommentAsync(string eventId, string commentId);
        public Task<List<ProposedActivityModel>?> GetProposedActivitiesAsync(string unitId);
        // Adds an activity to the unit's calendar; what Terrain answered, as it did not need to be understood
        public Task<ProgramWriteResult> CreateUnitEventAsync(string unitId, object body);
        // The same for the group's calendar
        public Task<ProgramWriteResult> CreateGroupActivityAsync(string groupId, object body);
        // An activity as Terrain gives it, unread, to be sent back with changes; blank when it could not be read
        public Task<string> GetEventRawAsync(string eventId);
        // Changes an activity in Terrain to the whole of what the text says
        public Task<ProgramWriteResult> UpdateEventAsync(string eventId, string eventJson);
        // Cancels an activity: Terrain removes it from the calendars
        public Task<ProgramWriteResult> DeleteEventAsync(string eventId);
        public Task<GetOASTreeResultsModel?> GetOASTreeAsync(string stream);
        public Task<GetOASTemplateResultModel?> GetOASTemplateAsync(string stream);
        public Task<GetUnitAchievementsResultsModel> GetUnitOASAchievements(string unit, string stream, string branch, int stage);
        public Task<T> GetUnitAchievementsOfType<T>(string unitId, string type) where T : class, new();
        public Task<GetSIAResultsModel> GetSIAResultsForMember(string memberId);
        public Task<GetSIAResultModel> GetSIAResultForMember(string memberId, string achievementId);
        public Task<string> GetSIATemplateJsonAsync(string section, string part);
        public Task<GetGroupLifeResultModel> GetGroupLifeForUnit(string unitId);
        public Task<List<UnitMemberMetricsModel>> GetUnitMetrics(string unitId);
        public Task<double?> GetMemberPeakAwardProgress(string memberId, string section);
        public Task RevokeAssumedProfiles();
        public Task AssumeProfile(string memberId);
        // A Scout's logbook totals (their profile must be assumed); null when Terrain did not answer with a Scout's totals, so that is not kept
        public Task<GetMemberLogbookMetricsResultModel?> TryGetMemberLogbookMetrics(string memberId);
        // When the oldest of these Scouts' kept Special Interest Area records, or logbooks, was read; null when none are kept
        public Task<DateTime?> HeldSiaSinceAsync(IEnumerable<string> memberIds);
        public Task<DateTime?> HeldLogbookSinceAsync(IEnumerable<string> memberIds);
        // Compares an event as the list now shows it with when it was last listed, and drops what is kept of it if it differs (see EventListCheck)
        public Task CheckListedEventAsync(Topo.Model.Program.Event listed);
        public Task<GetMemberLogbookMetricsResultModel> GetMemberLogbookMetrics(string memberId);
        public Task<GetMemberLogbookSummaryResultModel> GetMemberLogbookSummary(string memberId);
        public Task<GetMemberLogbookDetailResultModel> GetMemberLogbookDetail(string memberId, string logbookId);
        public Task<GetAdditionalAwardsSpecificationsResultModel> GetAdditionalAwardSpecifications();
        public Task<GetUnitAchievementsResultModel> GetUnitAdditionalAwardAchievements(string unitId);
        public Task<GetApprovalsResultModel> GetUnitApprovals(string unitId, string status);
        public Task<string?> PostSubmissionAssessment(string submissionId, ApprovalAction action);
        public Task<string> GetMemberAchievementJson(string memberId, string achievementId, string achievementType);
        public Task<string> GetTemplateJson(string path);
        public Task<GetMemberAchievementResultModel> GetMemberAchievementResult(string member_id, string achievement_id, string achievement_type);
        public Task<GetMilestoneResultModel> GetMilestoneResultsForMember(string memberId);
        public Task<GetIntroductionResultsModel> GetIntroductionToScoutingResultsForMember(string memberId);
        public Task<GetIntroductionResultsModel> GetIntroductionToSectionResultsForMember(string memberId);
        public Task<GetUnitAchievementsResultsModel> GetOASResultsForMember(string memberId);
        public Task<GetPeakAwardsResultsModel> GetAdventurousJourneyResultsForMember(string memberId);
        public Task<GetPeakAwardsResultsModel> GetCourseReflectionResultsForMember(string memberId);
        public Task<GetPeakAwardsResultsModel> GetPersonalReflectionResultsForMember(string memberId);
        public Task<GetPeakAwardsResultsModel> GetPeakAwardResultsForMember(string memberId);
        public Task<Topo.Model.AdditionalAwards.GetUnitAchievementsResultModel> GetAdditionalAwardResultsForMember(string memberId);
        public Task<GetMemberAchievementsResultModel> GetAllAchievementsForMember(string memberId);
        public Task<List<GroupUnit>> GetGroupUnitsAsync(string groupId);
        public Task<List<GroupMember>> GetGroupMembersAsync(string groupId);
        public Task<UnitPatrolModel[]?> GetUnitPatrolsAsync(string unitId);
        public Task<(PatrolWriteResult result, string patrolId)> CreatePatrolAsync(string groupId, string unitId, string patrolName);
        public Task<PatrolWriteResult> PutPatrolMemberAsync(string groupId, string patrolId, string memberId, string duty);
        public Task<PatrolWriteResult> DeletePatrolMemberAsync(string groupId, string patrolId, string memberId);
        public Task<PatrolWriteResult> PutUnitMemberAsync(string groupId, string unitId, string memberId, string duty, bool unitCouncil);
        public Task<string> GetUnitAchievementsJsonAsync(string unitId, string type);
        public Task<string> GetTemplateJsonAsync(string templatePath);
        // A template as it was at an earlier version, for a record written on an older form
        public Task<string> GetTemplateVersionJsonAsync(string templatePath, int version);
    }

    public class TerrainAPIService : ITerrainAPIService
    {
        private readonly HttpClient _httpClient;
        private readonly StorageService _storageService;
        private readonly Topo.Model.Cache.DataCache _dataCache;
        private readonly string cognitoAddress = "https://cognito-idp.ap-southeast-2.amazonaws.com/";
        private readonly string membersAddress = "https://members.terrain.scouts.com.au/";
        private readonly string eventsAddress = "https://events.terrain.scouts.com.au/";
        private readonly string templatesAddress = "https://templates.terrain.scouts.com.au/";
        private readonly string achievementsAddress = "https://achievements.terrain.scouts.com.au/";
        private readonly string metricsAddress = "https://metrics.terrain.scouts.com.au/";
        private readonly List<string> clientIds = new List<string>
        {
            "6v98tbc09aqfvh52fml3usas3c",
            "5g9rg6ppc5g1pcs5odb7nf7hf9",
            "1u4uajve0lin0ki5n6b61ovva7",
            "21m9o832lp5krto1e8ioo6ldg2"
        };
        private readonly ILogger<TerrainAPIService> _logger;

        public TerrainAPIService(HttpClient httpClient, StorageService storageService, ILogger<TerrainAPIService> logger,
            Topo.Model.Cache.DataCache dataCache)
        {
            _dataCache = dataCache;
            _httpClient = httpClient;
            _storageService = storageService;
            _logger = logger;
        }

        public async Task<AuthenticationResultModel?> LoginAsync(string? branch, string? username, string? password)
        {
            AuthenticationResultModel authenticationResultModel = new AuthenticationResultModel();
            var savedClientId = "";
            //TODO Persist savedClientId to browser storage
            var result = "";
            var initiateAuth = new InitiateAuthModel();
            initiateAuth.ClientMetadata = new ClientMetadata();
            initiateAuth.AuthFlow = "USER_PASSWORD_AUTH";
            initiateAuth.AuthParameters = new AuthParameters();
            initiateAuth.AuthParameters.USERNAME = $"{branch}-{username}";
            initiateAuth.AuthParameters.PASSWORD = password;
            if (!string.IsNullOrEmpty(savedClientId))
            {
                initiateAuth.ClientId = savedClientId;
                var content = JsonConvert.SerializeObject(initiateAuth);
                result = await SendRequest(HttpMethod.Post, cognitoAddress, content, "AWSCognitoIdentityProviderService.InitiateAuth");
                var authenticationSuccessResult = JsonConvert.DeserializeObject<AuthenticationSuccessResultModel>(result);
                if (authenticationSuccessResult?.AuthenticationResult != null)
                {
                    authenticationResultModel.AuthenticationSuccessResultModel = authenticationSuccessResult;
                    _storageService.ClientId = savedClientId;
                }
            }
            else
            {
                foreach (var clientId in clientIds)
                {
                    initiateAuth.ClientId = clientId;
                    var content = JsonConvert.SerializeObject(initiateAuth);
                    result = await SendRequest(HttpMethod.Post, cognitoAddress, content, "AWSCognitoIdentityProviderService.InitiateAuth");
                    var authenticationSuccessResult = JsonConvert.DeserializeObject<AuthenticationSuccessResultModel>(result);
                    if (authenticationSuccessResult?.AuthenticationResult != null)
                    {
                        authenticationResultModel.AuthenticationSuccessResultModel = authenticationSuccessResult;
                        _storageService.ClientId = clientId;
                        //TODO Persist savedClientId to browser storage
                        break;
                    }
                }
            }
            if (authenticationResultModel.AuthenticationSuccessResultModel.AuthenticationResult == null)
            {
                var authenticationErrorResultModel = JsonConvert.DeserializeObject<AuthenticationErrorResultModel>(result);
                authenticationResultModel.AuthenticationErrorResultModel = authenticationErrorResultModel;
            }

            return authenticationResultModel;
        }

        public async Task<GetUserResultModel?> GetUserAsync()
        {
            AccessTokenModel accessToken = new AccessTokenModel() { AccessToken = _storageService.AuthenticationResult?.AccessToken };
            var content = JsonConvert.SerializeObject(accessToken);
            var result = await SendRequest(HttpMethod.Post, cognitoAddress, content, "AWSCognitoIdentityProviderService.GetUser");
            var getUserResultModel = JsonConvert.DeserializeObject<GetUserResultModel>(result);

            return getUserResultModel;
        }

        public async Task RefreshTokenAsync()
        {
            if (_storageService.TokenExpiry < DateTime.Now)
            {
                var initiateAuth = new InitiateAuthModel();
                initiateAuth.ClientMetadata = new ClientMetadata();
                initiateAuth.AuthFlow = "REFRESH_TOKEN_AUTH";
                initiateAuth.ClientId = _storageService.ClientId;
                initiateAuth.AuthParameters = new AuthParameters();
                initiateAuth.AuthParameters.REFRESH_TOKEN = _storageService?.AuthenticationResult?.RefreshToken;
                initiateAuth.AuthParameters.DEVICE_KEY = null;
                var content = JsonConvert.SerializeObject(initiateAuth);
                var result = await SendRequest(HttpMethod.Post, cognitoAddress, content, "AWSCognitoIdentityProviderService.InitiateAuth");
                var authenticationResult = JsonConvert.DeserializeObject<AuthenticationSuccessResultModel>(result);
                if (_storageService != null && _storageService.AuthenticationResult != null)
                {
                    _storageService.AuthenticationResult.AccessToken = authenticationResult?.AuthenticationResult?.AccessToken;
                    _storageService.AuthenticationResult.IdToken = authenticationResult?.AuthenticationResult?.IdToken;
                    _storageService.AuthenticationResult.ExpiresIn = authenticationResult?.AuthenticationResult?.ExpiresIn;
                    _storageService.AuthenticationResult.TokenType = authenticationResult?.AuthenticationResult?.TokenType;
                    _storageService.TokenExpiry = DateTime.Now.AddSeconds((authenticationResult?.AuthenticationResult?.ExpiresIn ?? 0) - 60);
                }
            }
        }

        public async Task RevokeTokenAsync()
        {
            var refreshToken = _storageService.AuthenticationResult?.RefreshToken;
            if (string.IsNullOrEmpty(refreshToken))
            {
                return;
            }
            var content = JsonConvert.SerializeObject(new RevokeTokenModel { Token = refreshToken, ClientId = _storageService.ClientId });
            await SendRequest(HttpMethod.Post, cognitoAddress, content, "AWSCognitoIdentityProviderService.RevokeToken");
        }

        public async Task<GetProfilesResultModel> GetProfilesAsync()
        {
            await RefreshTokenAsync();
            string requestUri = $"{membersAddress}profiles";
            var result = await SendRequest(HttpMethod.Get, requestUri);
            var getProfilesResultModel = DeserializeObject<GetProfilesResultModel>(result);

            return getProfilesResultModel;
        }

        public async Task<GetMembersResultModel?> GetMembersAsync(string selectedUnitId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{membersAddress}units/{selectedUnitId}/members";
            var result = await CachedGetList(requestUri, "the members");
            var getMembersResultModel = DeserializeObject<GetMembersResultModel>(result);

            return getMembersResultModel;
        }

        public async Task<GetMemberResultModel?> GetMemberAsync(string memberId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{membersAddress}members/{memberId}";
            var result = await SendRequest(HttpMethod.Get, requestUri);
            return DeserializeObject<GetMemberResultModel>(result);
        }

        public async Task<GetMembersResultModel?> GetMembersForPatrolAsync(string patrolId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{membersAddress}patrols/{patrolId}/members";
            var result = await CachedGet(requestUri);
            var getMembersResultModel = DeserializeObject<GetMembersResultModel>(result);

            return getMembersResultModel;
        }

        public async Task<GetCalendarsResultModel?> GetCalendarsAsync(string userId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{eventsAddress}members/{userId}/calendars";
            var (succeeded, result) = await SendRequestWithStatus(HttpMethod.Get, requestUri);
            // null when Terrain did not give the calendars: an error read as an account with none would be sent back as the selection
            if (!succeeded)
            {
                return null;
            }
            var getCalendarsResultModel = DeserializeObject<GetCalendarsResultModel>(result);

            return getCalendarsResultModel;
        }

        public async Task PutCalendarsAsync(string userId, GetCalendarsResultModel putCalendarsResultModel)
        {
            // A plain youth only sees events they are invited to, so their calendar choice is left as it is
            if (_storageService.IsPlainYouth)
            {
                return;
            }

            await RefreshTokenAsync();

            string requestUri = $"{eventsAddress}members/{userId}/calendars";
            var content = JsonConvert.SerializeObject(putCalendarsResultModel);
            await SendRequest(HttpMethod.Put, requestUri, content);
        }

        public async Task<GetEventsResultModel?> GetEventsAsync(string userId, DateTime fromDate, DateTime toDate)
        {
            await RefreshTokenAsync();

            var fromDateString = fromDate.ToString("s");
            var toDateString = toDate.ToString("s");
            string requestUri = $"{eventsAddress}members/{userId}/events?start_datetime={fromDateString}&end_datetime={toDateString}";
            var (succeeded, result) = await SendRequestWithStatus(HttpMethod.Get, requestUri);
            // null when Terrain did not give the list, which is not the same as there being no events
            if (!succeeded)
            {
                return null;
            }
            var getEventsResultModel = DeserializeObject<GetEventsResultModel>(result);

            return getEventsResultModel;
        }

        // Records additional awards in Terrain, the way its Record Achievements page does; Terrain cannot remove a record.
        public async Task<TerrainCallResult> RecordAdditionalAwardsAsync(string unitId, IEnumerable<(string memberId, string awardId, DateTime awarded)> items)
        {
            await RefreshTokenAsync();
            var body = JsonConvert.SerializeObject(new
            {
                items = items.Select(i => new
                {
                    member_id = i.memberId,
                    achievement_type = "additional_award",
                    achievement_meta = new { additional_award_id = i.awardId },
                    date_awarded = i.awarded.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
                })
            });
            return await SendWriteRequest(HttpMethod.Put, $"{achievementsAddress}units/{unitId}/achievements?type=additional_award", body);
        }

        // The comments on an event, newest first. Topo keeps its badge records as comments on one event (see Model/BadgeStore).
        public async Task<GetEventCommentsResultModel?> GetEventCommentsAsync(string eventId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{eventsAddress}events/{eventId}/comments";
            var (succeeded, result) = await SendRequestWithStatus(HttpMethod.Get, requestUri);
            if (!succeeded)
            {
                return null;
            }
            return DeserializeObject<GetEventCommentsResultModel>(result) ?? new GetEventCommentsResultModel();
        }

        // The events the member organises. Unlike the calendar read this shows an event whatever calendars are switched on.
        public async Task<GetEventsResultModel?> GetOrganisedEventsAsync(string userId)
        {
            await RefreshTokenAsync();

            var result = await SendRequest(HttpMethod.Get, $"{eventsAddress}members/{userId}/organised-events");
            return DeserializeObject<GetEventsResultModel>(result);
        }

        // Creates a planned group event (204, no id comes back). Needs a group leader.
        public async Task<TerrainCallResult> CreateGroupEventAsync(string groupId, string eventJson)
        {
            await RefreshTokenAsync();
            return await SendWriteRequest(HttpMethod.Post, $"{eventsAddress}groups/{groupId}/events", eventJson);
        }

        public async Task<TerrainCallResult> PostEventCommentAsync(string eventId, string memberId, string text)
        {
            await RefreshTokenAsync();
            var body = JsonConvert.SerializeObject(new { member_id = memberId, text });
            return await SendWriteRequest(HttpMethod.Post, $"{eventsAddress}events/{eventId}/comments", body);
        }

        public async Task<TerrainCallResult> DeleteEventCommentAsync(string eventId, string commentId)
        {
            await RefreshTokenAsync();
            return await SendWriteRequest(HttpMethod.Delete, $"{eventsAddress}events/{eventId}/comments/{commentId}", "");
        }

        public async Task<GetEventResultModel?> GetEventAsync(string eventId)
        {
            await RefreshTokenAsync();

            string requestUri = EventUri(eventId);
            var result = await CachedGet(requestUri, body => Topo.Model.Cache.OldEvents.IsOld(body, DateTime.UtcNow));
            var getEventResultModel = DeserializeObject<GetEventResultModel>(result);

            return getEventResultModel;
        }

        // The activities the unit's youth have proposed in Terrain; null when Terrain could not be read
        public async Task<List<ProposedActivityModel>?> GetProposedActivitiesAsync(string unitId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{eventsAddress}units/{unitId}/proposals";
            var result = await CachedGet(requestUri);
            return ProposedActivities.Parse(result);
        }

        public Task<ProgramWriteResult> CreateUnitEventAsync(string unitId, object body)
            => SendProgramWrite(HttpMethod.Post, $"{eventsAddress}units/{unitId}/events", body);

        public Task<ProgramWriteResult> CreateGroupActivityAsync(string groupId, object body)
            => SendProgramWrite(HttpMethod.Post, $"{eventsAddress}groups/{groupId}/events", body);

        public async Task<string> GetEventRawAsync(string eventId)
        {
            await RefreshTokenAsync();
            return await SendRequest(HttpMethod.Get, $"{eventsAddress}events/{eventId}");
        }

        public Task<ProgramWriteResult> UpdateEventAsync(string eventId, string eventJson)
            => SendProgramWrite(HttpMethod.Patch, $"{eventsAddress}events/{eventId}", eventJson);

        public Task<ProgramWriteResult> DeleteEventAsync(string eventId)
            => SendProgramWrite(HttpMethod.Delete, $"{eventsAddress}events/{eventId}");

        // A write, which unlike the reads says what Terrain answered: a refused one must not look like a success
        private async Task<ProgramWriteResult> SendProgramWrite(HttpMethod httpMethod, string requestUri, object? body = null)
        {
            await RefreshTokenAsync();

            var httpRequest = new HttpRequestMessage(httpMethod, requestUri);
            httpRequest.Headers.Add("authorization", _storageService?.AuthenticationResult?.IdToken);
            httpRequest.Headers.Add("accept", "application/json, text/plain, */*");
            if (body != null)
            {
                httpRequest.Content = new StringContent(body is string text ? text : JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
            }
            try
            {
                var response = await _httpClient.SendAsync(httpRequest);
                var responseContent = await response.Content.ReadAsStringAsync();
                _logger.LogInformation($"Version: {_storageService?.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; Write: {httpMethod} {requestUri}; StatusCode: {(int)response.StatusCode}");
                return new ProgramWriteResult { StatusCode = (int)response.StatusCode, Body = responseContent };
            }
            catch (Exception ex)
            {
                _logger.LogInformation($"Version: {_storageService?.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; Write: {httpMethod} {requestUri}; Exception: {ex}");
                return new ProgramWriteResult { StatusCode = 0, Body = ex.Message };
            }
        }

        public async Task<GetOASTreeResultsModel?> GetOASTreeAsync(string stream)
        {
            await RefreshTokenAsync();

            string requestUri = $"{templatesAddress}oas/{stream}/tree.json";
            var result = await CachedGet(requestUri);
            var getOASTreeResultsModel = DeserializeObject<GetOASTreeResultsModel>(result);

            return getOASTreeResultsModel;
        }

        public async Task<GetOASTemplateResultModel?> GetOASTemplateAsync(string stream)
        {
            await RefreshTokenAsync();

            string requestUri = $"{templatesAddress}{stream}/latest.json";
            var result = await CachedGet(requestUri);
            var getOASTemplateResultModel = DeserializeObject<GetOASTemplateResultModel>(result);

            return getOASTemplateResultModel;
        }

        public async Task<GetUnitAchievementsResultsModel> GetUnitOASAchievements(string unit, string stream, string branch, int stage)
        {
            await RefreshTokenAsync();
            string requestUri = $"{achievementsAddress}units/{unit}/achievements?type=outdoor_adventure_skill&stream={stream}&branch={branch}&stage={stage}";
            var responseContentResult = await CachedGet(requestUri);
            // Remove uploaded files from response before deserialising
            responseContentResult = responseContentResult.Replace("\"file_uploader\": [],", "");
            responseContentResult = responseContentResult.Replace("\"file_uploader\": []", "");
            var fileUploaderStart = responseContentResult.IndexOf("\"file_uploader\":");
            while (fileUploaderStart > 0)
            {
                var padding = 1;
                var fileUploaderEnd = responseContentResult.IndexOf("]", fileUploaderStart);
                var fileUploaderEndNextChar = responseContentResult.Substring(fileUploaderEnd, 2);
                if (fileUploaderEndNextChar == "],")
                    padding = 2;
                var fileUploader = responseContentResult.Substring(fileUploaderStart, fileUploaderEnd - fileUploaderStart + padding);
                responseContentResult = responseContentResult.Replace(fileUploader, "");
                fileUploaderStart = responseContentResult.IndexOf("\"file_uploader\":", fileUploaderStart);
            }
            var getUnitAchievementsResultsModel = DeserializeObject<GetUnitAchievementsResultsModel>(responseContentResult);

            return getUnitAchievementsResultsModel ?? new GetUnitAchievementsResultsModel();
        }

        public async Task<GetSIAResultsModel> GetSIAResultsForMember(string memberId)
        {
            await RefreshTokenAsync();

            var requestUri = SiaResultsUri(memberId);
            var result = await CachedGet(requestUri);
            var getSIAResultsModel = DeserializeObject<GetSIAResultsModel>(result);

            return getSIAResultsModel ?? new GetSIAResultsModel();
        }

        // The questions of a section's SIA plan or review ("plan" or "review") as Terrain words them
        public async Task<string> GetSIATemplateJsonAsync(string section, string part)
        {
            await RefreshTokenAsync();

            string requestUri = $"{templatesAddress}sia/{section}/{part}/latest.json";
            return await CachedGet(requestUri);
        }

        public async Task<GetSIAResultModel> GetSIAResultForMember(string memberId, string achievementId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}members/{memberId}/achievements/{achievementId}?type=special_interest_area";
            var result = await CachedGet(requestUri);
            var getSIAResultModel = DeserializeObject<GetSIAResultModel>(result);

            return getSIAResultModel ?? new GetSIAResultModel();
        }

        // Every member's records of one kind in the unit, in a single call. T is the model that matches the kind of record
        // (the same ones the per-member reads return), so the caller picks it: GetUnitAchievementsOfType<GetMilestoneResultModel>(unit, "milestone").
        // The records include a member's earlier sections, so callers still pick out the section they want.
        public async Task<T> GetUnitAchievementsOfType<T>(string unitId, string type) where T : class, new()
        {
            await RefreshTokenAsync();

            var requestUri = $"{achievementsAddress}units/{unitId}/achievements?type={type}";
            var result = await CachedGet(requestUri);
            if (type == "outdoor_adventure_skill")
                result = RemoveFileUploaderFromContent(result);

            return DeserializeObject<T>(result) ?? new T();
        }

        public async Task<GetGroupLifeResultModel> GetGroupLifeForUnit(string unitId)
        {
            await RefreshTokenAsync();

            var requestUri = $"{metricsAddress}units/{unitId}/members?limit=999";
            var result = await SendRequest(HttpMethod.Get, requestUri);
            var getGroupLifeResultModel = DeserializeObject<GetGroupLifeResultModel>(result);

            return getGroupLifeResultModel ?? new GetGroupLifeResultModel();
        }

        // One member's Peak Award Progress (0-100), the same figure as in the unit metrics, which a plain youth can't read
        public async Task<double?> GetMemberPeakAwardProgress(string memberId, string section)
        {
            await RefreshTokenAsync();

            var requestUri = $"{achievementsAddress}members/{memberId}/peak-award-progress?section={Uri.EscapeDataString(section)}";
            var result = await SendRequest(HttpMethod.Get, requestUri);
            return DeserializeObject<UnitMemberAchievementMetricsModel>(result)?.peak_award_progress;
        }

        // The figures behind Terrain's Group Life table, one row per member in the unit
        public async Task<List<UnitMemberMetricsModel>> GetUnitMetrics(string unitId)
        {
            await RefreshTokenAsync();

            var requestUri = $"{membersAddress}units/{unitId}/metrics";
            var result = await CachedGet(requestUri);
            var unitMetrics = DeserializeObject<List<UnitMemberMetricsModel>>(result);

            return unitMetrics ?? new List<UnitMemberMetricsModel>();
        }

        // Only leaders assume other members' profiles, so a youth has nothing to revoke
        public async Task RevokeAssumedProfiles()
        {
            if (!_storageService.IsLeader)
            {
                return;
            }

            await RefreshTokenAsync();

            var requestUri = $"{membersAddress}revoke-assumed-profiles";
            var result = await SendRequest(HttpMethod.Post, requestUri);
        }

        public async Task AssumeProfile(string memberId)
        {
            if (!_storageService.IsLeader)
            {
                return;
            }

            await RefreshTokenAsync();

            var requestUri = $"{membersAddress}members/{memberId}/assume-profiles";
            var result = await SendRequest(HttpMethod.Post, requestUri);
        }

        public async Task<GetMemberLogbookMetricsResultModel> GetMemberLogbookMetrics(string memberId)
        {
            await RefreshTokenAsync();

            var requestUri = $"{achievementsAddress}members/{memberId}/logbook-metrics";
            var result = await SendRequest(HttpMethod.Get, requestUri);
            var getMemberLogbookMetrics = DeserializeObject<GetMemberLogbookMetricsResultModel>(result);

            return getMemberLogbookMetrics ?? new GetMemberLogbookMetricsResultModel();
        }
        public async Task<GetMemberLogbookSummaryResultModel> GetMemberLogbookSummary(string memberId)
        {
            await RefreshTokenAsync();

            var requestUri = LogbookUri(memberId);
            var result = await CachedGet(requestUri);
            var getMemberLogbookSummary = DeserializeObject<GetMemberLogbookSummaryResultModel>(result);

            return getMemberLogbookSummary ?? new GetMemberLogbookSummaryResultModel();
        }

        public async Task<GetMemberLogbookDetailResultModel> GetMemberLogbookDetail(string memberId, string logbookId)
        {
            await RefreshTokenAsync();

            var requestUri = $"{achievementsAddress}members/{memberId}/logbook/{logbookId}";
            var result = await CachedGet(requestUri);
            var getMemberLogbookDetail = DeserializeObject<GetMemberLogbookDetailResultModel>(result);

            return getMemberLogbookDetail ?? new GetMemberLogbookDetailResultModel();
        }

        public async Task<GetAdditionalAwardsSpecificationsResultModel> GetAdditionalAwardSpecifications()
        {
            await RefreshTokenAsync();

            var requestUri = $"{templatesAddress}additional-awards/specifications.json";
            var result = await CachedGet(requestUri);
            result = result.Replace("\n", "");
            var getAditionalAwardsSpecifications = DeserializeObject<GetAdditionalAwardsSpecificationsResultModel>("{ \"AwardDescriptions\": " + result + "}");

            return getAditionalAwardsSpecifications ?? new GetAdditionalAwardsSpecificationsResultModel();
        }

        public async Task<GetUnitAchievementsResultModel> GetUnitAdditionalAwardAchievements(string unitId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}units/{unitId}/achievements?type=additional_award";
            var result = await CachedGet(requestUri);
            var getUnitAchievementsResult = DeserializeObject<GetUnitAchievementsResultModel>(result);

            return getUnitAchievementsResult ?? new GetUnitAchievementsResultModel();
        }

        public async Task<GetApprovalsResultModel> GetUnitApprovals(string unitId, string status)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}units/{unitId}/submissions?status={status}";
            var result = await CachedGetList(requestUri, "the approvals");
            var getApprovalsResult = DeserializeObject<GetApprovalsResultModel>(result);

            return getApprovalsResult ?? new GetApprovalsResultModel();
        }

        // Approves or sends back a pending submission, as the buttons on Terrain's own Approvals page do.
        // Terrain answers 204 with no body when it worked. Returns null then, otherwise what went wrong in words for the
        // leader. Unlike SendRequest this looks at the status, because a write that did not happen must not be taken as done.
        // The request and response bodies are left out of the log: the comment is the leader's own words about a member.
        public async Task<string?> PostSubmissionAssessment(string submissionId, ApprovalAction action)
        {
            await RefreshTokenAsync();

            var requestUri = $"{achievementsAddress}submissions/{Uri.EscapeDataString(submissionId)}/assessments";
            try
            {
                var httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUri)
                {
                    Content = new StringContent(JsonConvert.SerializeObject(action.ToRequestBody()), Encoding.UTF8, "application/json")
                };
                httpRequest.Headers.Add("authorization", _storageService?.AuthenticationResult?.IdToken);
                httpRequest.Headers.Add("accept", "application/json, text/plain, */*");

                var response = await _httpClient.SendAsync(httpRequest);
                _logger.LogInformation($"Version: {_storageService.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; Request: POST {requestUri} ({action.Outcome}); StatusCode: {(int)response.StatusCode}");
                if (response.IsSuccessStatusCode)
                {
                    return null;
                }
                return (int)response.StatusCode switch
                {
                    401 => "Terrain did not accept your sign in. Sign in again and retry.",
                    403 => "Terrain says you do not have permission to do this.",
                    404 => "Terrain could not find this request. It may already have been dealt with.",
                    _ => $"Terrain did not accept it (status {(int)response.StatusCode})."
                };
            }
            catch (Exception ex)
            {
                _logger.LogInformation($"Version: {_storageService.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; Request: POST {requestUri} ({action.Outcome}); Exception: {ex.Message}");
                return "Could not reach Terrain. Check your connection and try again.";
            }
        }

        // The achievement record as Terrain sends it (answers and uploads included), for the submission details
        public async Task<string> GetMemberAchievementJson(string memberId, string achievementId, string achievementType)
        {
            await RefreshTokenAsync();

            var requestUri = $"{achievementsAddress}members/{Uri.EscapeDataString(memberId)}/achievements/{Uri.EscapeDataString(achievementId)}?type={Uri.EscapeDataString(achievementType)}";
            return await CachedGet(requestUri);
        }

        // A template file such as sia/scout/plan/2.json; a path that does not exist comes back as something that is not JSON
        public async Task<string> GetTemplateJson(string path)
        {
            await RefreshTokenAsync();

            return await CachedGet($"{templatesAddress}{path}");
        }

        public async Task<GetMemberAchievementResultModel> GetMemberAchievementResult(string member_id, string achievement_id, string achievement_type)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}members/{member_id}/achievements/{achievement_id}?type={achievement_type}";
            var result = await CachedGet(requestUri);
            var getMemberAchievementResultModel = DeserializeObject<GetMemberAchievementResultModel>(result);

            return getMemberAchievementResultModel ?? new GetMemberAchievementResultModel();
        }

        public async Task<GetMilestoneResultModel> GetMilestoneResultsForMember(string memberId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}members/{memberId}/achievements?type=milestone";
            var result = await CachedGet(requestUri);
            var getMilestoneResultModel = DeserializeObject<GetMilestoneResultModel>(result);

            return getMilestoneResultModel ?? new GetMilestoneResultModel();
        }

        public async Task<GetIntroductionResultsModel> GetIntroductionToScoutingResultsForMember(string memberId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}members/{memberId}/achievements?type=intro_scouting";
            var result = await CachedGet(requestUri);
            var getIntroductionResultsModel = DeserializeObject<GetIntroductionResultsModel>(result);

            return getIntroductionResultsModel ?? new GetIntroductionResultsModel();
        }

        public async Task<GetIntroductionResultsModel> GetIntroductionToSectionResultsForMember(string memberId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}members/{memberId}/achievements?type=intro_section";
            var result = await CachedGet(requestUri);
            var getIntroductionResultsModel = DeserializeObject<GetIntroductionResultsModel>(result);

            return getIntroductionResultsModel ?? new GetIntroductionResultsModel();
        }

        public async Task<GetUnitAchievementsResultsModel> GetOASResultsForMember(string memberId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}members/{memberId}/achievements?type=outdoor_adventure_skill";
            var result = await CachedGet(requestUri);
            result = RemoveFileUploaderFromContent(result);
            var getUnitAchievementsResultsModel = DeserializeObject<GetUnitAchievementsResultsModel>(result);

            return getUnitAchievementsResultsModel ?? new GetUnitAchievementsResultsModel();
        }

        public async Task<GetPeakAwardsResultsModel> GetAdventurousJourneyResultsForMember(string memberId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}members/{memberId}/achievements?type=adventurous_journey";
            var result = await CachedGet(requestUri);
            var getAdventurousJourneyResultsModel = DeserializeObject<GetPeakAwardsResultsModel>(result);

            return getAdventurousJourneyResultsModel ?? new GetPeakAwardsResultsModel();
        }

        public async Task<GetPeakAwardsResultsModel> GetCourseReflectionResultsForMember(string memberId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}members/{memberId}/achievements?type=course_reflection";
            var result = await CachedGet(requestUri);
            var getCourseReflectionResultsModel = DeserializeObject<GetPeakAwardsResultsModel>(result);

            return getCourseReflectionResultsModel ?? new GetPeakAwardsResultsModel();
        }

        public async Task<GetPeakAwardsResultsModel> GetPersonalReflectionResultsForMember(string memberId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}members/{memberId}/achievements?type=personal_reflection";
            var result = await CachedGet(requestUri);
            var getPersonalReflectionResultsModel = DeserializeObject<GetPeakAwardsResultsModel>(result);

            return getPersonalReflectionResultsModel ?? new GetPeakAwardsResultsModel();
        }

        public async Task<Topo.Model.AdditionalAwards.GetUnitAchievementsResultModel> GetAdditionalAwardResultsForMember(string memberId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}members/{memberId}/achievements?type=additional_award";
            var result = await CachedGet(requestUri);
            var additionalAwardResultsModel = DeserializeObject<Topo.Model.AdditionalAwards.GetUnitAchievementsResultModel>(result);

            return additionalAwardResultsModel ?? new Topo.Model.AdditionalAwards.GetUnitAchievementsResultModel();
        }

        // Every achievement type in one list; the only place the unit a record was submitted under (latest_submission) shows
        public async Task<GetMemberAchievementsResultModel> GetAllAchievementsForMember(string memberId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}members/{memberId}/achievements";
            var result = await CachedGet(requestUri);
            var achievementsResultModel = DeserializeObject<GetMemberAchievementsResultModel>(result);

            return achievementsResultModel ?? new GetMemberAchievementsResultModel();
        }

        // The unit's patrols (id and name), needed to say which patrol a member goes into. Null if Terrain couldn't be read.
        public async Task<UnitPatrolModel[]?> GetUnitPatrolsAsync(string unitId)
        {
            await RefreshTokenAsync();

            var requestUri = $"{membersAddress}units/{unitId}/patrols";
            var result = await CachedGet(requestUri);
            return DeserializeObject<GetUnitPatrolsResultModel>(result)?.results;
        }

        // Terrain answers a new patrol with 200 and { id, unit_id, name }
        public async Task<(PatrolWriteResult result, string patrolId)> CreatePatrolAsync(string groupId, string unitId, string patrolName)
        {
            var result = await SendWrite(HttpMethod.Post, $"{membersAddress}groups/{groupId}/patrols", new { name = patrolName, unit_id = unitId });
            var created = result.Success ? DeserializeObject<UnitPatrolModel>(result.Body) : null;
            return (result, created?.id ?? "");
        }

        // Adds the member to the patrol, or changes their duty in it (204). It does not take them out of any other patrol.
        public Task<PatrolWriteResult> PutPatrolMemberAsync(string groupId, string patrolId, string memberId, string duty)
            => SendWrite(HttpMethod.Put, $"{membersAddress}groups/{groupId}/patrols/{patrolId}/members/{memberId}", new { duty });

        public Task<PatrolWriteResult> DeletePatrolMemberAsync(string groupId, string patrolId, string memberId)
            => SendWrite(HttpMethod.Delete, $"{membersAddress}groups/{groupId}/patrols/{patrolId}/members/{memberId}");

        // Sets the member's unit duty and whether they are on the unit council. Terrain wants both every time.
        public Task<PatrolWriteResult> PutUnitMemberAsync(string groupId, string unitId, string memberId, string duty, bool unitCouncil)
            => SendWrite(HttpMethod.Put, $"{membersAddress}groups/{groupId}/units/{unitId}/members/{memberId}", new { duty, unit_council = unitCouncil });

        // Unlike SendRequest, which hides a failed call by returning an empty string, a write has to say whether it worked.
        private async Task<PatrolWriteResult> SendWrite(HttpMethod httpMethod, string requestUri, object? body = null)
        {
            await RefreshTokenAsync();

            var httpRequest = new HttpRequestMessage(httpMethod, requestUri);
            httpRequest.Headers.Add("authorization", _storageService?.AuthenticationResult?.IdToken);
            httpRequest.Headers.Add("accept", "application/json, text/plain, */*");
            if (body != null)
            {
                httpRequest.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
            }
            try
            {
                var response = await _httpClient.SendAsync(httpRequest);
                var responseContent = await response.Content.ReadAsStringAsync();
                _logger.LogInformation($"Version: {_storageService?.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; Write: {httpMethod} {requestUri}; StatusCode: {(int)response.StatusCode}");
                return new PatrolWriteResult { StatusCode = (int)response.StatusCode, Body = responseContent };
            }
            catch (Exception ex)
            {
                _logger.LogInformation($"Version: {_storageService?.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; Write: {httpMethod} {requestUri}; Exception: {ex}");
                return new PatrolWriteResult { StatusCode = 0, Body = ex.Message };
            }
        }

        // The units of a group, named. Only works for groups the user belongs to (other groups give 403).
        public async Task<List<GroupUnit>> GetGroupUnitsAsync(string groupId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{membersAddress}groups/{groupId}/units";
            var result = await CachedGet(requestUri);
            try
            {
                var token = JToken.Parse(result);
                var units = token as JArray ?? (token as JObject)?["results"] as JArray;
                return units?.ToObject<List<GroupUnit>>() ?? new List<GroupUnit>();
            }
            catch (Exception)
            {
                return new List<GroupUnit>();
            }
        }

        // The group's current members, including those with no unit
        public async Task<List<GroupMember>> GetGroupMembersAsync(string groupId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{membersAddress}groups/{groupId}/members";
            var result = await SendRequest(HttpMethod.Get, requestUri);
            var groupMembersResultModel = DeserializeObject<GetGroupMembersResultModel>(result);

            return groupMembersResultModel?.results ?? new List<GroupMember>();
        }

        // Every member's achievements of one type in the unit, in a single call, exactly as Terrain returns them (for reports
        // that need every answer). The records include a member's earlier sections.
        public async Task<string> GetUnitAchievementsJsonAsync(string unitId, string type)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}units/{unitId}/achievements?type={type}";
            return await CachedGet(requestUri);
        }

        // A template as it was at a version (milestone/scout/review/1 at version 2), which is how a record's own form is found
        public async Task<string> GetTemplateVersionJsonAsync(string templatePath, int version)
        {
            await RefreshTokenAsync();

            string requestUri = $"{templatesAddress}{templatePath}/{version}.json";
            return await CachedGet(requestUri);
        }

        // What a template asks, by its path, for example "sia/cub/plan" or "oas/bushcraft/3"
        public async Task<string> GetTemplateJsonAsync(string templatePath)
        {
            await RefreshTokenAsync();

            string requestUri = $"{templatesAddress}{templatePath}/latest.json";
            return await CachedGet(requestUri);
        }

        public async Task<GetPeakAwardsResultsModel> GetPeakAwardResultsForMember(string memberId)
        {
            await RefreshTokenAsync();

            string requestUri = $"{achievementsAddress}members/{memberId}/achievements?type=peak_award";
            var result = await CachedGet(requestUri);
            var getPeakAwardResultsModel = DeserializeObject<GetPeakAwardsResultsModel>(result);

            return getPeakAwardResultsModel ?? new GetPeakAwardsResultsModel();
        }

        // A call that changes Terrain, sent as JSON, that reports what came back instead of only the body. A rejection from the
        // events host can carry no CORS header, so the browser reports it as no reply at all; that comes back as status 0.
        private async Task<TerrainCallResult> SendWriteRequest(HttpMethod httpMethod, string requestUri, string jsonBody)
        {
            var httpRequest = new HttpRequestMessage(httpMethod, requestUri);
            if (!string.IsNullOrEmpty(jsonBody))
            {
                httpRequest.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
            }
            httpRequest.Headers.Add("authorization", _storageService?.AuthenticationResult?.IdToken);
            httpRequest.Headers.Add("accept", "application/json, text/plain, */*");
            try
            {
                var response = await _httpClient.SendAsync(httpRequest);
                var body = await response.Content.ReadAsStringAsync();
                _logger.LogInformation($"Version: {_storageService.Version}; Request: {httpMethod} {requestUri}; StatusCode: {(int)response.StatusCode}");
                return new TerrainCallResult { Success = response.IsSuccessStatusCode, StatusCode = (int)response.StatusCode, Body = body };
            }
            catch (Exception ex)
            {
                _logger.LogInformation($"Version: {_storageService.Version}; Request: {httpMethod} {requestUri}; Exception: {ex.Message}");
                return new TerrainCallResult { Success = false, StatusCode = 0, Body = ex.Message };
            }
        }

        // A read that a page may have asked to go through the data cache (see CacheScope)
        private Task<string> CachedGet(string requestUri, Func<string, bool>? keep = null) =>
            _dataCache.ReadThroughAsync(CacheKey(requestUri), () => SendRequestWithStatus(HttpMethod.Get, requestUri), keep);

        // The same for a list a page cannot do without: throws when Terrain did not give it and no earlier copy is kept, so that it is not taken
        // for an empty one
        private async Task<string> CachedGetList(string requestUri, string what)
        {
            var statusCode = 0;
            var result = await _dataCache.ReadThroughAsync(CacheKey(requestUri), async () =>
            {
                var answer = await SendRequestWithStatusCode(HttpMethod.Get, requestUri);
                statusCode = answer.StatusCode;
                return (answer.StatusCode is >= 200 and < 300 && TerrainReadException.IsList(answer.Body), answer.Body);
            });
            return TerrainReadException.IsList(result) ? result : throw new TerrainReadException(what, statusCode);
        }

        private string CacheKey(string requestUri) => $"{_storageService.CacheKeyPrefix}|get|{requestUri}";

        private string SiaResultsUri(string memberId) => $"{achievementsAddress}members/{memberId}/achievements?type=special_interest_area";

        private string LogbookUri(string memberId) => $"{achievementsAddress}members/{memberId}/logbook";

        private string EventUri(string eventId) => $"{eventsAddress}events/{eventId}";

        public Task<DateTime?> HeldSiaSinceAsync(IEnumerable<string> memberIds) => OldestHeldAsync(memberIds.Select(SiaResultsUri));

        public Task<DateTime?> HeldLogbookSinceAsync(IEnumerable<string> memberIds) => OldestHeldAsync(memberIds.Select(LogbookUri));

        private async Task<DateTime?> OldestHeldAsync(IEnumerable<string> requestUris)
        {
            DateTime? oldest = null;
            foreach (var requestUri in requestUris)
            {
                var held = await _dataCache.GetAsync<string>(CacheKey(requestUri));
                if (held != null && (oldest == null || held.FetchedUtc < oldest))
                {
                    oldest = held.FetchedUtc;
                }
            }
            return oldest;
        }

        public async Task CheckListedEventAsync(Topo.Model.Program.Event listed)
        {
            if (await Topo.Model.Cache.EventListCheck.ChangedAsync(_dataCache, $"{_storageService.CacheKeyPrefix}|listed|{listed.id}", listed))
            {
                await _dataCache.RemoveAsync(CacheKey(EventUri(listed.id)));
            }
        }

        public async Task<GetMemberLogbookMetricsResultModel?> TryGetMemberLogbookMetrics(string memberId)
        {
            await RefreshTokenAsync();

            var requestUri = $"{achievementsAddress}members/{memberId}/logbook-metrics";
            var result = await SendRequest(HttpMethod.Get, requestUri);
            // an error answers with a message and no results
            return result.Contains("\"results\"") ? DeserializeObject<GetMemberLogbookMetricsResultModel>(result) : null;
        }

        private async Task<string> SendRequest(HttpMethod httpMethod, string requestUri, string content = "", string xAmzTargetHeader = "") =>
            (await SendRequestWithStatus(httpMethod, requestUri, content, xAmzTargetHeader)).Body;

        private async Task<(bool Succeeded, string Body)> SendRequestWithStatus(HttpMethod httpMethod, string requestUri, string content = "",
            string xAmzTargetHeader = "")
        {
            var (statusCode, body) = await SendRequestWithStatusCode(httpMethod, requestUri, content, xAmzTargetHeader);
            return (statusCode is >= 200 and < 300, body);
        }

        // The status code is 0 when there was no answer
        private async Task<(int StatusCode, string Body)> SendRequestWithStatusCode(HttpMethod httpMethod, string requestUri, string content = "",
            string xAmzTargetHeader = "")
        {
            HttpRequestMessage httpRequest = new HttpRequestMessage(httpMethod, requestUri);
            if (!string.IsNullOrEmpty(content))
                httpRequest.Content = new StringContent(content, Encoding.UTF8, "application/x-amz-json-1.1");
            if (string.IsNullOrEmpty(xAmzTargetHeader))
                httpRequest.Headers.Add("authorization", _storageService?.AuthenticationResult?.IdToken);
            else
                httpRequest.Headers.Add("X-Amz-Target", xAmzTargetHeader);
            httpRequest.Headers.Add("accept", "application/json, text/plain, */*");
            //httpRequest.Headers.Add("X-Amz-User-Agent", "aws-amplify/0.1.x js");

            var response = new HttpResponseMessage();
            try
            {
                response = await _httpClient.SendAsync(httpRequest);
                var responseContent = response.Content.ReadAsStringAsync();
                var result = responseContent.Result;
                _logger.LogInformation($"Version: {_storageService.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; Request: {requestUri}");
                _logger.LogInformation($"Version: {_storageService.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; Response: {result}");
                return ((int)response.StatusCode, result);
            }
            catch( Exception ex )
            {
                _logger.LogInformation($"Version: {_storageService.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; Request: {requestUri}");
                _logger.LogInformation($"Version: {_storageService.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; StatusCode: {response.StatusCode}");
                _logger.LogInformation($"Version: {_storageService.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; Exception: {ex}");
                return (0, "");
            }

        }

        private T DeserializeObject<T>(string result)
        {
            try
            {
                return JsonConvert.DeserializeObject<T>(result);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Version: {_storageService.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; Error deserialising: {typeof(T)}");
                _logger.LogError($"Version: {_storageService.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; String being processed: {result}");
                _logger.LogError($"Version: {_storageService.Version}; Date: {DateTime.Now.ToString("dd/MM/yyyy : HH:mm:ss")}; Exception message: {ex.Message}");
            }
            return JsonConvert.DeserializeObject<T>("");
        }

        private string RemoveFileUploaderFromContent(string responseContentResult)
        {
            // Remove uploaded files from response before deserialising
            responseContentResult = responseContentResult.Replace("\"file_uploader\": [],", "");
            responseContentResult = responseContentResult.Replace("\"file_uploader\": []", "");
            var fileUploaderStart = responseContentResult.IndexOf("\"file_uploader\":");
            while (fileUploaderStart > 0)
            {
                var padding = 1;
                var fileUploaderEnd = responseContentResult.IndexOf("]", fileUploaderStart);
                var fileUploaderEndNextChar = responseContentResult.Substring(fileUploaderEnd, 2);
                if (fileUploaderEndNextChar == "],")
                    padding = 2;
                var fileUploader = responseContentResult.Substring(fileUploaderStart, fileUploaderEnd - fileUploaderStart + padding);
                responseContentResult = responseContentResult.Replace(fileUploader, "");
                fileUploaderStart = responseContentResult.IndexOf("\"file_uploader\":", fileUploaderStart);
            }

            return responseContentResult;
        }
    }
}
