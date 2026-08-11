using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Drawing;
using DocumentFormat.OpenXml.EMMA;
using DocumentFormat.OpenXml.Math;
using IISHF.Core.Hubs;
using IISHF.Core.Infrastructure;
using IISHF.Core.Interfaces;
using IISHF.Core.Models;
using IISHF.Core.Models.ServiceBusMessage;
using Lucene.Net.Index;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;
using IISHF.Core.Services.Data;
using Microsoft.Extensions.Configuration;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.Filters;
using Umbraco.Extensions;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;
using static Org.BouncyCastle.Crypto.Engines.SM2Engine;
using IMediaService = IISHF.Core.Interfaces.IMediaService;

namespace IISHF.Core.Controllers.ApiControllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class EventsController : ControllerBase
    {
        private readonly IPublishedContentQuery _contentQuery;
        private readonly IContentService _contentService;
        private readonly IMemberService _memberService;
        private readonly IMemberManager _memberManager;
        private readonly ITournamentService _tournamentService;
        private readonly IRosterService _rosterService;
        private readonly IEventResultsService _eventResultsService;
        private readonly IMediaService _mediaService;
        private readonly ITeamService _teamService;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IEmailService _emailService;
        private readonly INMAService _nmaService;
        private readonly ILogger<EventsController> _logger;
        private readonly IHubContext<DataHub> _hubContext;
        private readonly IMediaService _iishfMediaService;
        private readonly IBackgroundTaskQueue _backgroundQueue;
        private readonly SqlTournamentDataService _tournamentData;
        private readonly IEventDataService _eventDataService;
        private readonly bool _useCustomTables;
        private readonly JsonSerializerOptions _options;

        public EventsController(
            IPublishedContentQuery contentQuery,
            IContentService contentService,
            IMemberService memberService,
            IMemberManager memberManager,
            ITournamentService tournamentService,
            IRosterService rosterService,
            IEventResultsService eventResultsService,
            IMediaService mediaService,
            ITeamService teamService,
            IHttpContextAccessor httpContextAccessor,
            IEmailService emailService,
            INMAService nmaService,
            ILogger<EventsController> logger,
            IHubContext<DataHub> hubContext,
            IMediaService iishfMediaService,
            IBackgroundTaskQueue backgroundQueue,
            SqlTournamentDataService tournamentData,
            IEventDataService eventDataService,
            IConfiguration configuration
            )
        {
            _contentQuery = contentQuery;
            _contentService = contentService;
            _memberService = memberService;
            _memberManager = memberManager;
            _tournamentService = tournamentService;
            _rosterService = rosterService;
            _eventResultsService = eventResultsService;
            _mediaService = mediaService;
            _teamService = teamService;
            _httpContextAccessor = httpContextAccessor;
            _emailService = emailService;
            _nmaService = nmaService;
            _logger = logger;
            _hubContext = hubContext;
            _iishfMediaService = iishfMediaService;
            _backgroundQueue = backgroundQueue;
            _tournamentData = tournamentData;
            _eventDataService = eventDataService;
            _useCustomTables = configuration.GetValue<bool>("EventDataStore:UseCustomTables");

            _options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };
        }

        [HttpPost("Team")]
        public IActionResult PostTeam([FromBody] Team model)
        {
            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null)
            {
                return NotFound();
            }

            var teamId = _tournamentService.CreateEventTeam(model, tournament);

            return Created(new Uri(teamId.Id.ToString(), UriKind.RelativeOrAbsolute), teamId.Id.ToString());
        }

        [HttpPut("Group")]
        public async Task<IActionResult> GroupTeams([FromBody]GroupInformation model )
        {
            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null)
            {
                return NotFound();
            }

            await _tournamentService.SetTeamsInGroup(model, tournament);

            if (_useCustomTables)
            {
                foreach (var teamGroup in model.TeamGroups)
                    await _eventDataService.UpdateTeamGroupAsync(tournament.Key, tournament.Name, teamGroup.TeamName, teamGroup.Group);
            }

            return Ok();
        }

        [HttpPost("Roster")]
        public async Task<IActionResult> PostRosterMember([FromBody] RosterMembers model)
        {
            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null)
            {
                return NotFound();
            }

            var team = _tournamentService.GetTournamentTeamByName(model.TeamName, tournament);

            if (team == null)
            {
                return NotFound();
            }

            await _rosterService.UpsertRosterMembers(model, team);

            // Dual-write to SQL
            await _tournamentData.UpsertRosterMembersAsync(
                tournament.Key, tournament.Name, team.Key, team.Name,
                model.ItcRosterMembers.Select(r => new Infrastructure.Database.Models.RosterMemberRow
                {
                    RosterMemberKey = r.Id > 0 ? _contentQuery.Content(r.Id)?.Key ?? Guid.NewGuid() : Guid.NewGuid(),
                    LicenseNumber   = r.License,
                    FirstName       = r.FirstName,
                    LastName        = r.LastName,
                    PlayerName      = r.PlayerName,
                    DateOfBirth     = r.DateOfBirth.HasValue ? r.DateOfBirth.Value.ToDateTime(TimeOnly.MinValue) : null,
                    Gender          = r.Gender,
                    Nationality     = r.Nationality,
                    Role            = r.Role,
                    JerseyNumber    = r.JerseyNumber,
                    IsBenchOfficial = r.IsBenchOfficial,
                    IsGuest         = r.IsGuest,
                    NmaCheck        = r.NmaCheck,
                    IishfCheck      = r.IISHFCheck,
                    Comments        = r.Comments
                }).ToList());

            return Ok();
        }

        [HttpPut("Statistics")]
        public IActionResult PutStatistics([FromBody] UpdatePlayerStatistics model)
        {
            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null) return NotFound();

            var tournamentKey  = tournament.Key;
            var tournamentName = tournament.Name;
            var capturedModel  = model;

            _backgroundQueue.QueueBackgroundWorkItem(async (sp, ct) =>
            {
                var eventDataService = sp.GetRequiredService<IEventDataService>();
                var hubContext       = sp.GetRequiredService<IHubContext<DataHub>>();

                await eventDataService.UpdatePlayerStatisticsAsync(tournamentKey, tournamentName, capturedModel);
                await hubContext.Clients.All.SendAsync("UpdatePlayerStats", capturedModel.EventYear, capturedModel.TitleEvent, ct);
            });

            return Accepted();
        }

        [HttpPut("Ranking")]
        //[ApiKeyAuthorize]
        public IActionResult PutRanking([FromBody] Rankings model)
        {
            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null) return NotFound();

            var tournamentKey  = tournament.Key;
            var tournamentName = tournament.Name;
            var capturedModel  = model;

            _backgroundQueue.QueueBackgroundWorkItem(async (sp, ct) =>
            {
                var eventDataService = sp.GetRequiredService<IEventDataService>();
                var hubContext       = sp.GetRequiredService<IHubContext<DataHub>>();

                await eventDataService.UpdateGroupRankingAsync(tournamentKey, tournamentName, capturedModel);
                await hubContext.Clients.All.SendAsync("UpdateGroupRanking", capturedModel.EventYear, capturedModel.TitleEvent, ct);
            });

            return Accepted();
        }

        [HttpPut("Placement")]
        //[ApiKeyAuthorize]
        public IActionResult PutPlacement([FromBody] TeamPlacements model)
        {
            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null) return NotFound();

            var tournamentKey  = tournament.Key;
            var tournamentName = tournament.Name;
            var capturedModel  = model;

            _backgroundQueue.QueueBackgroundWorkItem(async (sp, ct) =>
            {
                var eventDataService = sp.GetRequiredService<IEventDataService>();
                var hubContext       = sp.GetRequiredService<IHubContext<DataHub>>();

                await eventDataService.UpdateFinalPlacementAsync(tournamentKey, tournamentName, capturedModel);
                await hubContext.Clients.All.SendAsync("UpdateFinalPlacement", capturedModel.EventYear, capturedModel.TitleEvent, ct);
            });

            return Accepted();
        }

        [HttpPut("ScheduleGame")]
        //[ApiKeyAuthorize]
        public IActionResult PutScheduleGame([FromBody] UpdateTeamScores model)
        {
            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null) return NotFound("Tournament not found");

            var tournamentKey  = tournament.Key;
            var tournamentName = tournament.Name;
            var capturedModel  = model;

            _backgroundQueue.QueueBackgroundWorkItem(async (sp, ct) =>
            {
                var eventDataService = sp.GetRequiredService<IEventDataService>();
                var hubContext       = sp.GetRequiredService<IHubContext<DataHub>>();
                var logger           = sp.GetRequiredService<ILogger<EventsController>>();

                try
                {
                    await eventDataService.UpdateGameScoresAsync(tournamentKey, tournamentName, capturedModel);
                    foreach (var score in capturedModel.Scores)
                        await hubContext.Clients.All.SendAsync("UpdateScores", score.GameNumber, score.HomeScore, score.AwayScore, ct);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error during background score update for tournament {Key}", tournamentKey);
                }
            });

            return Accepted();
        }

        [HttpPut("ScheduleGame/placement")]
        //[ApiKeyAuthorize]
        public async Task<IActionResult> PutSchedulePlacementGame([FromBody] CreateScheduleGames model)
        {
            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);
            if (tournament == null)
            {
                return NotFound("Tournament not found");
            }
            try
            {
                await _tournamentService.UpdateEventGame(model, tournament);

                if (_useCustomTables)
                    await _eventDataService.UpsertScheduleGameAsync(tournament.Key, tournament.Name, model);

                var outModel = await _tournamentService.GetScheduleAndResults(model.EventYear, model.TitleEvent, 0, 0, false);

                var gameNumbers = model.Games.Select(x => x.GameNumber).ToList();

                outModel.ScheduleAndResults = outModel.ScheduleAndResults
                    .Where(x => gameNumbers.Contains(x.GameNumber))
                    .ToList();

                await _hubContext.Clients.All.SendAsync("UpdateSelectedGamesWithTeams", outModel);
            }
            catch (NullReferenceException nEx)
            {
                return NotFound(nEx.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An unhandled exception has been thrown");
                throw;
            }

            return NoContent();
        }

        [HttpPost("ScheduleGame")]
        //[ApiKeyAuthorize]
        public async Task<IActionResult> PostScheduleGame([FromBody] CreateScheduleGames model)
        {
            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null)
            {
                return NotFound();
            }

            _tournamentService.CreateEventGame(model, tournament);

            if (_useCustomTables)
                await _eventDataService.UpsertScheduleGameAsync(tournament.Key, tournament.Name, model);

            return NoContent();
        }

        [HttpPut("Gamesheet")]
        public async Task<IActionResult> PutGameSheetLetters([FromForm] GameSheets model)
        {

            var file = model.GamesSheet;
            if (file.Length == 0)
            {
                return BadRequest("File not valid");
            }

            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null)
            {
                return NotFound();
            }

            var game = tournament.Children.FirstOrDefault(x => x.Name == model.GameNumber.ToString() && x.ContentType.Alias == "game");

            if (game == null)
            {
                return NotFound();
            }

            await _tournamentService.AddGameSheetToGame(model.GamesSheet, model.GameNumber.ToString(), game);
            await _hubContext.Clients.All.SendAsync("UpdateGamesWithTeams", model.EventYear, model.TitleEvent);


            return NoContent();
        }


        [HttpPut("VideoFeed")]
        public IActionResult PutVideoFeeed([FromBody] VideoFeeds model)
        {
            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null)
            {
                return NotFound();
            }

            _mediaService.SetVideoFeed(model, tournament);

            return NoContent();
        }

        [HttpPut("VideoFeed/SetDelay")]
        public IActionResult PutVideoFeedDelay([FromBody] LiveFeedDelay model)
        {
            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null)
            {
                return NotFound();
            }

            var capturedModel = model;
            var capturedTournamentId = tournament.Id;

            _backgroundQueue.QueueBackgroundWorkItem(async (sp, ct) =>
            {
                var contextFactory = sp.GetRequiredService<Umbraco.Cms.Core.Web.IUmbracoContextFactory>();
                var hubContext = sp.GetRequiredService<IHubContext<DataHub>>();

                using (contextFactory.EnsureUmbracoContext())
                {
                    var contentService = sp.GetRequiredService<IContentService>();
                    var now = DateTime.UtcNow;
                    var feeds = contentService.GetPagedChildren(capturedTournamentId, 0, int.MaxValue, out _)
                        .Where(c => c.ContentType.Alias == "liveFeeds")
                        .OrderBy(c => c.GetValue<DateTime>("liveFeedDateTime"))
                        .ToList();

                    var currentFeed = feeds.LastOrDefault(c => c.GetValue<DateTime>("liveFeedDateTime") <= now);
                    var feedsToUpdate = feeds.Where(c => c.GetValue<DateTime>("liveFeedDateTime") > now).ToList();
                    if (currentFeed != null) feedsToUpdate.Insert(0, currentFeed);

                    foreach (var feed in feedsToUpdate)
                    {
                        var existing = feed.GetValue<DateTime>("liveFeedDateTime");
                        feed.SetValue("liveFeedDateTime", existing.AddMinutes(capturedModel.DelayMinutes));
                        contentService.SaveAndPublish(feed);
                    }
                }

                await hubContext.Clients.All.SendAsync("UpdateLiveFeeds", capturedModel.EventYear, capturedModel.TitleEvent, ct);
            });

            return Accepted();
        }

        [HttpPut("VideoFeed/UpdateUrl")]
        public IActionResult PutVideoFeedUpdateUrl([FromBody] VideoFeedUpdate model)
        {
            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null)
            {
                return NotFound();
            }

            // Validate feed exists by Id before accepting
            var feedExists = tournament.Children()
                .Any(c => c.ContentType.Alias == "liveFeeds" && c.Id == model.FeedId);

            if (!feedExists)
            {
                return NotFound($"No live feed with Id '{model.FeedId}' was found for this event.");
            }

            var capturedModel = model;

            _backgroundQueue.QueueBackgroundWorkItem(async (sp, ct) =>
            {
                var contextFactory = sp.GetRequiredService<Umbraco.Cms.Core.Web.IUmbracoContextFactory>();
                var hubContext = sp.GetRequiredService<IHubContext<DataHub>>();

                using (contextFactory.EnsureUmbracoContext())
                {
                    var contentService = sp.GetRequiredService<IContentService>();
                    var content = contentService.GetById(capturedModel.FeedId);
                    if (content != null)
                    {
                        if (!string.IsNullOrWhiteSpace(capturedModel.FeedName))
                            content.Name = capturedModel.FeedName;

                        var linkObject = new { name = capturedModel.FeedName, url = capturedModel.FeedUri, target = "_blank" };
                        content.SetValue("liveFeedUrl", System.Text.Json.JsonSerializer.Serialize(new[] { linkObject }));

                        if (capturedModel.LiveFeedDateTime.HasValue)
                            content.SetValue("liveFeedDateTime", capturedModel.LiveFeedDateTime.Value);

                        contentService.SaveAndPublish(content);
                    }
                }

                await hubContext.Clients.All.SendAsync("UpdateLiveFeeds", capturedModel.EventYear, capturedModel.TitleEvent, ct);
            });

            return Accepted();
        }

        [HttpPost("SanctionedEvent")]
        public IActionResult PostTournament([FromBody] TournamentModel model)
        {
            var iishfEventId = _tournamentService.CreateEvent(model);

            return iishfEventId == null
                ? NotFound()
                : Created(new Uri(iishfEventId.ToString(), UriKind.RelativeOrAbsolute), iishfEventId.ToString());
        }

        [HttpPut("itc")]
        [HttpPut("itc/submit")]
        [UmbracoMemberAuthorize]
        public async Task<IActionResult> PutItcRoster([FromBody] TeamInformationSubmission model)
        {
            var tournament = _tournamentService.GetTournament(model.EventId);

            if (tournament == null)
            {
                return NotFound();
            }

            var team = _tournamentService.GetTournamentTeamByName(model.TeamName, tournament);

            if (team == null && tournament.Value<string>("sanctionNUmber").StartsWith('A'))
            {
                return NotFound();

            }

            // Not specifically looking for B events as this could expand in the future
            if (team == null && !tournament.Value<string>("sanctionNUmber").StartsWith('A'))
            {
                var eventTeamModel = new Team
                {
                    TeamName = model.TeamName,
                    EventId = model.EventId,
                    CountryIso3 = string.Empty, // Need to get this from the form.
                    EventYear = model.EventYear,
                    IsChampionships = false,
                    TitleEvent = string.Empty, // Not a title event,
                    Group = string.Empty, // Not in our control and not known at the point of data entry
                    TeamUrl = null, // can try and get this from submitted information
                };

                if (model.NmaTeamId != 0)
                {
                    eventTeamModel.TeamId = model.NmaTeamId;
                }

                if (model.NmaKey != Guid.Empty)
                {
                    eventTeamModel.NamKey = model.NmaKey;
                }

                if (model.NmaTeamKey != Guid.Empty)
                {
                    eventTeamModel.TeamKey = model.NmaTeamKey;
                }

                var eventTeam = _tournamentService.CreateEventTeam(eventTeamModel, tournament);

                // Get updated tournament information
                tournament = _tournamentService.GetTournament(model.EventId);
                team = _tournamentService.GetTournamentTeamByName(eventTeam.PublishName, tournament);


                if (team == null)
                {
                    return NotFound();
                }

                await _tournamentService.SetSelectTeamCreator(team);

            }

            // update jersey colours for event team
            await _tournamentService.UpdateTeamProperties(string.IsNullOrWhiteSpace(model.JerseyOne) ? "#000000" : model.JerseyOne, "jerseyOneColour", team);
            await _tournamentService.UpdateTeamProperties(string.IsNullOrWhiteSpace(model.JerseyTwo) ? "#ffffff" : model.JerseyTwo, "jerseyTwoColour", team);

            await _tournamentService.UpdateTeamProperties(model.TeamSignatory, "teamSignatory", team);
            await _tournamentService.UpdateTeamProperties(model.IssuingCountry, "countryIso3", team);

            var result = await _rosterService.UpsertRosterMembers(model, team);

            var responseModel = new ItcModel()
            {
                ItcRosterMembers = result.ItcRosterMembers,
                JerseyOneColour = model.JerseyOne,
                JerseyTwoColour = model.JerseyTwo,
                TeamId = team.Id
            };

            if (model.SubmitToHost)
            {
                // All players (not bench officials) must have a valid date of birth before submission
                var playersWithoutDob = model.ItcRosterMembers
                    .Where(r => !r.IsBenchOfficial && (r.DateOfBirth == null || r.DateOfBirth == default))
                    .Select(r => $"{r.FirstName} {r.LastName}".Trim())
                    .ToList();

                if (playersWithoutDob.Any())
                {
                    return BadRequest(new
                    {
                        error = "Missing date of birth",
                        message = "All players must have a date of birth before the ITC can be submitted.",
                        players = playersWithoutDob
                    });
                }

                await _tournamentService.SetTeamItcSubmissionDateFromTeam(team);
                var nmaTeam = _contentQuery.Content(team.Value<Guid>("nMATeamKey"));
                team = _contentQuery.Content(team.Id);
                await _tournamentService.NotifyNmaApprover(tournament, nmaTeam, team);
            }

            var json = JsonSerializer.Serialize(responseModel);
            return Ok(json);
        }

        [HttpPut("itc/unsubmit/tournament/{tournamentId}/team/{teamKey}")]
        [UmbracoMemberAuthorize]
        public async Task<IActionResult> UnsubmitItc(int tournamentId, Guid teamKey)
        {
            var tournament = _tournamentService.GetTournament(tournamentId);

            if (tournament == null)
            {
                return NotFound();
            }

            var team = _tournamentService.GetTournamentTeamByKey(teamKey, tournament);

            if (team == null && tournament.Value<string>("sanctionNUmber").StartsWith('A'))
            {
                return NotFound();

            }

            await _tournamentService.UnsubmitItc(team);
            await _tournamentService.CopyItc(team);

            return NoContent();
        }

        [HttpPut("itc/approve/{approver}/tournament/{tournamentId}/team/{teamName}")]
        [HttpPut("itc/approve/tournament/{tournamentId}/team/{teamName}")]
        [UmbracoMemberAuthorize]
        public async Task<IActionResult> ItcApprove(int tournamentId, string teamName, [FromBody] ITCRosterMemberpproval model, string approver = "")
        {
            var setAsApproved = model.RosterApprovals.All(x => x.Approved);
            var isNma = approver.ToLower() == "nma";
            var isIISHF = approver.ToLower() == "iishf";

            if (!string.IsNullOrWhiteSpace(approver) && !setAsApproved)
            {
                return BadRequest("Not all roster members approved");
            }

            var tournament = _tournamentService.GetTournament(tournamentId);

            if (tournament == null)
            {
                return NotFound();
            }

            var team = _tournamentService.GetTournamentTeamByName(teamName, tournament);
            var nmaTeam = _contentQuery.Content(team.Value<Guid>("nMATeamKey"));

            if (team == null)
            {
                return NotFound();
            }

            await _tournamentService.SetNmaCheckValue(model.RosterApprovals, isNma);

            if (isNma && setAsApproved)
            {
                await _tournamentService.SetTeamItcNmaApprovalDate(team);

                team = _contentQuery.Content(team.Id);

                await _tournamentService.NotifyIISHFApprover(tournament, nmaTeam, team);
                return NoContent();
            }

            if (isIISHF && setAsApproved)
            {
                await _tournamentService.SetTeamItcIISHFApprovalDate(team);
                // refresh team after save
                team = _contentQuery.Content(team.Id);
                var pdfFileName =
                    $"ITC_{tournament.Parent.Name}_{team.Name}_{DateTime.Now.ToString("yyyyMMdd-HHmmss")}.pdf";
                var excelFileName =
                    $"ITC_{tournament.Parent.Name}_{team.Name}_{DateTime.Now.ToString("yyyyMMdd-HHmmss")}.xlsx";

                var template = _iishfMediaService.GetMediaTemplate("ITCApprovedInternalTemplate");
                var templateUri = _iishfMediaService.GetTemplateUrl(template);

                var itcExcel = await _tournamentService.GenerateItcAsExcelFile(team, tournament);
                await _emailService.SendItc("thf@iishf.com", new List<string>(), "THF Manager", "IISHF Event Name", templateUri,
                    $"{tournament.Name} ITC Approved - {team.Name}", team.Name, itcExcel, excelFileName);

                var excelStream = new MemoryStream(itcExcel);
                await _teamService.AddItcToTeam(excelStream, $"ITC_{tournament.Parent.Name}_{team.Name}_{DateTime.Now.ToString("yyyyMMdd-HHmmss")}.xlsx", team);


                var itcPdf = _tournamentService.GenerateItcAsPdfFile(itcExcel);
                var pfdStream = new MemoryStream(itcPdf);

                await _teamService.AddItcToTeam(pfdStream, pdfFileName, team);

                var cc = new List<string>()
                {
                    "itc@iishf.com"
                };

                if (Guid.TryParse(team.Value<string>("nmaKey"), out var nmaGuid))
                {
                    var itcApprovers = await _nmaService.GetNMAITCApprovers(nmaGuid);
                    cc.AddRange(itcApprovers.Select(itcApprover => itcApprover.Email));
                }

                template = _iishfMediaService.GetMediaTemplate("ITCApprovedSendToHost");
                templateUri = _iishfMediaService.GetTemplateUrl(template);

                await _emailService.SendItc(tournament.Value<string>("hostEmail"), cc, tournament.Value<string>("hostContact"), "IISHF Event Name", templateUri,
                    $"{tournament.Name} ITC Approved - {team.Name}", team.Name, itcPdf, pdfFileName);

                return NoContent();
            }

            await _tournamentService.ResetNmaApproval(team);
            await _tournamentService.SetItcRejectionReason(team);

            await _tournamentService.NotifyTeamOfRejection(team, nmaTeam);

            return NoContent();
        }

        [HttpPost("itc/guest-permission-letters/tournament/{tournamentId}/team/{teamId}")]
        [UmbracoMemberAuthorize]
        public async Task<IActionResult> PostPersmisssionLetters([FromRoute] int tournamentId, [FromRoute] int teamId, [FromForm] IFormCollection formCollection)
        {

            var files = formCollection.Files;
            var lables = formCollection.Keys.ToList();

            var tournament = _tournamentService.GetTournament(tournamentId);

            if (tournament == null)
            {
                return NotFound();
            }

            var team = _tournamentService.GetTournamentTeamById(teamId, tournament);

            if (team == null)
            {
                return NotFound();
            }

            for (var i = 0; i < files.Count; i++)
            {
                var file = files[i];
                var label = lables[i];
                var content = await _teamService.AddPlayerPermissionDocumentToTeam(file, label, team);
            }

            return NoContent();
        }

        [HttpPut("team-information-submission")]
        [UmbracoMemberAuthorize]
        public async Task<IActionResult> PutTeamInformationSubmission(IFormCollection formCollection)
        {
            var files = formCollection.Files;
            var teamPhoto = files["teamPhotoDropzone"];
            var teamLogo = files["teamLogoDropzone"];
            var sponsors = files.Where(x => x.Name == "multipleFilesDropzone").ToList();

            var model = JsonSerializer.Deserialize<TeamInformationSubmission>(formCollection["json"].ToString(), _options);

            var tournament = _tournamentService.FindTournament(model.EventYear, model.TitleEvent);

            if (tournament == null)
            {
                return NotFound();
            }

            var team = _tournamentService.GetTournamentTeamByName(model.TeamName, tournament);

            if (team == null)
            {
                return NotFound();
            }

            var result = await _rosterService.UpsertRosterMembers(model, team);

            var nmaTeam = _contentQuery.Content(team.Value<Guid>("nMATeamKey"));
            await _teamService.UpdateNmaTeamHistory(model.TeamHistory, nmaTeam);

            if (teamPhoto != null)
            {
                var teamPhotoMedia = await _teamService.UploadTeamPhoto(teamPhoto, "TeamPhotos");
                await _teamService.AddImageToTeam(teamPhotoMedia, nmaTeam, "teamPhoto");
            }

            if (teamLogo != null)
            {
                var teamLogoMedia = await _teamService.UploadTeamPhoto(teamLogo, "Unsanitised Logos");
                await _teamService.AddImageToTeam(teamLogoMedia, nmaTeam, "teamLogo");
            }

            if (sponsors != null && sponsors.Any())
            {
                await _teamService.UploadSponsors(sponsors, nmaTeam, "Sponsors");
            }

            // update jersey colours for event team
            await _tournamentService.UpdateTeamProperties(model.JerseyOne, "jerseyOneColour", team);
            await _tournamentService.UpdateTeamProperties(model.JerseyTwo, "jerseyTwoColour", team);

            // Re-get nma team object and return saved \ published information
            nmaTeam = _contentQuery.Content(team.Value<Guid>("nMATeamKey"));
            var sponsorList = nmaTeam.Children.Where(x => x.ContentType.Alias == "sponsor")
                .Select(x => new SponsorImages
                {
                    Id = x.Id,
                    MediaId = x.Value<IPublishedContent>("sponsorImage").Id,
                    path = x.Value<IPublishedContent>("sponsorImage").Url()
                }).ToList();

            var teamPhotoUrl = nmaTeam.Value<IPublishedContent>("teamPhoto");
            var teamLogoUrl = nmaTeam.Value<IPublishedContent>("teamLogo");

            var responseModel = new TeamInformationModel
            {
                ItcRosterMembers = result.ItcRosterMembers,
                TeamPhotoPath = teamPhotoUrl == null ? string.Empty : teamPhotoUrl.Url(),
                TeamLogoPath = teamLogoUrl == null ? string.Empty : teamLogoUrl.Url(),
                SponsorPaths = sponsorList,
                TeamHistory = model.TeamHistory,
                JerseyOneColour = model.JerseyOne,
                JerseyTwoColour = model.JerseyTwo,
                SubmittedDate = model.SubmitToHost ? DateTime.UtcNow : null
            };

            if (model.SubmitToHost)
            {
                await _tournamentService.SetTeamInformationSubmissionDate(team);

                team = _contentQuery.Content(team.Id);
                await _tournamentService.SubmitTeamInformationToHost(tournament, nmaTeam, team);
            }

            return Ok(responseModel);
        }

        [HttpDelete]
        [Route("itc/guest-permission-letters/document/{contentId}/media/{mediaId}")]
        public async Task<IActionResult> DeletePermissionDocument(int contentId, int mediaId)
        {
            await _teamService.DeleteMedia(contentId, mediaId);

            return NoContent();
        }

        [HttpDelete]
        [Route("team-submission/team/{teamKey}/photo")]
        [UmbracoMemberAuthorize]
        public async Task<IActionResult> RemoveTeamPhoto([FromRoute] Guid teamKey)
        {
            var team = _contentQuery.Content(teamKey);
            if (team == null) return NotFound();

            var nmaTeam = _contentQuery.Content(team.Value<Guid>("nMATeamKey"));
            if (nmaTeam == null) return NotFound();

            await _teamService.RemoveImageFromTeam(nmaTeam, "teamPhoto");
            return NoContent();
        }

        [HttpDelete]
        [Route("team-submission/team/{teamKey}/logo")]
        [UmbracoMemberAuthorize]
        public async Task<IActionResult> RemoveTeamLogo([FromRoute] Guid teamKey)
        {
            var team = _contentQuery.Content(teamKey);
            if (team == null) return NotFound();

            var nmaTeam = _contentQuery.Content(team.Value<Guid>("nMATeamKey"));
            if (nmaTeam == null) return NotFound();

            await _teamService.RemoveImageFromTeam(nmaTeam, "teamLogo");
            return NoContent();
        }


        [HttpDelete]
        [Route("itc/team/title-event/{titleEvent}/championship/{isChampionship}/year/{eventYear}/team/{teamName}/roster-member/{rosterId}/")]
        [Route("team-submission/team/title-event/{titleEvent}/championship/{isChampionship}/year/{eventYear}/team/{teamName}/roster-member/{rosterId}/")]
        public async Task<IActionResult> DeleteFromRoster(string titleEvent, bool isChampionship, int eventYear, string teamName, int rosterId)
        {
            // Check we have the tournament
            var tournament = _tournamentService.FindTournament(eventYear, titleEvent);

            if (tournament == null)
            {
                return NotFound();
            }

            teamName = HttpUtility.UrlDecode(teamName);

            // Check team is in that tournament
            var team = _tournamentService.GetTournamentTeamByName(teamName, tournament);

            if (team == null)
            {
                return NotFound();
            }

            // Check roster member belongs to this team
            var rosterMember = _rosterService.FindRosterMemberById(rosterId, team);

            if (rosterMember == null)
            {
                return NotFound();
            }

            // delete roster member
            _rosterService.DeleteRosteredPlayer(rosterMember.Id);
            return NoContent();
        }


        [HttpDelete]
        [Route("itc/team/tournament/{tournamentId}/team/{teamName}/roster-member/{rosterId}/")]
        public async Task<IActionResult> DeleteFromRoster(int tournamentId, string teamName, int rosterId)
        {
            // Check we have the tournament
            var tournament = _tournamentService.GetTournament(
                tournamentId);

            if (tournament == null)
            {
                return NotFound();
            }

            teamName = HttpUtility.UrlDecode(teamName);

            // Check team is in that tournament
            var team = _tournamentService.GetTournamentTeamByName(teamName, tournament);

            if (team == null)
            {
                return NotFound();
            }

            // Check roster member belongs to this team
            var rosterMember = _rosterService.FindRosterMemberById(rosterId, team);

            if (rosterMember == null)
            {
                return NotFound();
            }

            // delete roster member
            _rosterService.DeleteRosteredPlayer(rosterMember.Id);
            return NoContent();
        }

        [HttpDelete]
        [Route("team-submission/team/title-event/{titleEvent}/championship/{isChampionship}/year/{eventYear}/team/{teamName}/sponsor/{sponsorId}/media/{mediaId}")]
        public async Task<IActionResult> DeleteSponsorImage(string titleEvent, bool isChampionship, int eventYear, string teamName, int sponsorId, int mediaId)
        {
            // Check we have the tournament
            var tournament = _tournamentService.FindTournament(eventYear, titleEvent);

            if (tournament == null)
            {
                return NotFound();
            }

            teamName = HttpUtility.UrlDecode(teamName);

            // Check team is in that tournament
            var team = _tournamentService.GetTournamentTeamByName(teamName, tournament);

            if (team == null)
            {
                return NotFound();
            }

            // Check roster member belongs to this team
            await _teamService.DeleteMedia(sponsorId, mediaId);

            return NoContent();
        }

        [HttpGet]
        [Route("search")]
        public async Task<IActionResult> Search(string searchText = "", string ageGroup = "")
        {
            // Empty ageGroup means no event has been selected yet
            if (string.IsNullOrWhiteSpace(ageGroup))
            {
                var json = new
                {
                    Id = 0,
                    Key = Guid.Empty,
                    Name = "Age group for this event event is required"
                };

                return Ok(new List<object> { json });
            }

            // to do select by current year - 1 

            var searchedTeams = _contentQuery.ContentAtRoot()
                .DescendantsOrSelfOfType("clubTeam").ToList();
                
                
                var decendents = searchedTeams.Where(x => (x.Value<string>("ageGroup") == ageGroup)
                            && x.Parent.Parent.Parent.Name == DateTime.Now.AddYears(-1).Year.ToString()
                            && x.Name.Contains(searchText, StringComparison.InvariantCultureIgnoreCase));
            
            Console.Write(decendents.ToList());

                var teams = decendents.Select(x => new
                {
                    Id = x.Id,
                    Key = x.Key,
                    Name = x.Name,
                    Country = x.Parent.Parent.Parent.Parent.Value<string>("iSO3"),
                    NmaKey = x.Parent.Parent.Parent.Parent.Key,
                    
                })
                .ToList();
            _logger.LogInformation(searchText); return Ok(teams);
        }

        [HttpPost]
        [Route("tournament/{tournamentId}/nma-team/{teamId}/tournament-team/{tournamentTeamId}")]
        public async Task<IActionResult> LinkTeamToTournamentTeam([FromRoute] int tournamentId, [FromRoute] int teamId, [FromRoute] int tournamentTeamId, [FromBody] TournamentBaseModel model)
        {
            var tournament = _tournamentService.GetTournament(tournamentId);
            if (tournament == null)
            {
                return NotFound("Tournament not found");
            }

            try
            {
                await _tournamentService.LinkNmaTeamToTournamentTeam(tournament, teamId, tournamentTeamId);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                throw;
            }

            return Ok();
        }
    }
}
