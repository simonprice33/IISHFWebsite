using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Wordprocessing;
using IISHF.Core.Interfaces;
using IISHF.Core.Models;
using IISHF.Core.Models.ServiceBusMessage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NPoco;
using System.Runtime;
using System.Text.Json;
using System.Text.RegularExpressions;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Infrastructure.Examine;
using IFileService = IISHF.Core.Interfaces.IFileService;
using IMediaService = Umbraco.Cms.Core.Services.IMediaService;

namespace IISHF.Core.Services
{
    public class TournamentService : ITournamentService
    {
        private readonly IPublishedContentQuery _contentQuery;
        private readonly IContentService _contentService;
        private readonly IMemberService _memberService;
        private readonly IMemberManager _memberManager;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IMediaService _umbracoMediaService;
        private readonly IWebHostEnvironment _webHostEnvironment;
        private readonly IMessageSender _messageSender;
        private readonly IFileService _fileService;
        private readonly INMAService _nmaService;
        private readonly IShortStringHelper _shortStringHelper;
        private readonly IContentTypeBaseServiceProvider _contentTypeBaseServiceProvider;
        private readonly IEmailService _emailService;
        private readonly Interfaces.IMediaService _iishfMediaService;
        private readonly MediaFileManager _mediaFileManager;
        private readonly MediaUrlGeneratorCollection _mediaUrlGeneratorCollection;
        private readonly ILogger<TournamentService> _logger;
        private readonly IEventDataService _eventDataService;
        private readonly bool _useCustomTables;
        private readonly bool _resolveGroupPositions;

        public TournamentService(
            IPublishedContentQuery contentQuery,
            IContentService contentService,
            IMemberService memberService,
            IMemberManager memberManager,
            IHttpContextAccessor httpContextAccessor,
            IMediaService umbracoMediaService,
            IWebHostEnvironment webHostEnvironment,
            IMessageSender messageSender,
            IFileService fileService,
            INMAService nmaService,
            IShortStringHelper shortStringHelper,
            IContentTypeBaseServiceProvider contentTypeBaseServiceProvider,
            IEmailService emailService,
            IISHF.Core.Interfaces.IMediaService iishfMediaService,
            MediaFileManager mediaFileManager,
            MediaUrlGeneratorCollection mediaUrlGeneratorCollection,
            ILogger<TournamentService> logger,
            IEventDataService eventDataService,
            IConfiguration configuration)
        {
            _contentQuery = contentQuery;
            _contentService = contentService;
            _memberService = memberService;
            _memberManager = memberManager;
            _httpContextAccessor = httpContextAccessor;
            _umbracoMediaService = umbracoMediaService;
            _webHostEnvironment = webHostEnvironment;
            _messageSender = messageSender;
            _fileService = fileService;
            _nmaService = nmaService;
            _shortStringHelper = shortStringHelper;
            _contentTypeBaseServiceProvider = contentTypeBaseServiceProvider;
            _emailService = emailService;
            _iishfMediaService = iishfMediaService;
            _mediaFileManager = mediaFileManager;
            _mediaUrlGeneratorCollection = mediaUrlGeneratorCollection;
            _logger = logger;
            _eventDataService = eventDataService;
            _useCustomTables = configuration.GetValue<bool>("EventDataStore:UseCustomTables");
            _resolveGroupPositions = configuration.GetValue<bool>("EventDataStore:ResolveGroupPositions");
        }

        public int? CreateEvent(TournamentModel model)
        {
            var rootContent = _contentQuery.ContentAtRoot().ToList();
            var tournament = rootContent
                .FirstOrDefault(x => x.Name == "Home")!.Children()?
                .FirstOrDefault(x => x.Name == "Tournaments")!.Children()?
                .FirstOrDefault(x => x.Name.ToLower().Contains(model.IsChampionships ? "championships" : "cup"))!
                .Children()
                .FirstOrDefault(x => x.Value<string>("EventShotCode") == model.TitleEvent);

            if (tournament == null)
            {
                return null;
            }

            var linkObject = new
            {
                name = $"{model.HostClub} Website",
                url = model.HostWebsite,
                target = "_blank",
            };

            var linkArray = new[] { linkObject };
            var jsonLinkArray = JsonSerializer.Serialize(linkArray);

            var iishfEvent = _contentService.Create(model.EventYear.ToString(), tournament.Id, "event");
            iishfEvent?.SetValue("eventStartDate", model.EventStartDate);
            iishfEvent?.SetValue("eventEndDate", model.EventEndDate);
            iishfEvent?.SetValue("hostClub", model.HostClub);
            iishfEvent?.SetValue("hostContact", model.HostContact);
            iishfEvent?.SetValue("hostPhoneNumber", model.HostPhoneNumber);
            iishfEvent?.SetValue("hostEmail", model.HostEmail);
            iishfEvent?.SetValue("hostWebSite", jsonLinkArray);
            iishfEvent?.SetValue("venueName", model.VenueName);
            iishfEvent?.SetValue("venueAddress", model.VenueAddress);
            iishfEvent?.SetValue("rinkSizeLength", model.RinkLength);
            iishfEvent?.SetValue("rinkSizeWidth", model.RinkWidth);
            iishfEvent?.SetValue("rinkFloor", model.RinkFloor);

            _contentService.SaveAndPublish(iishfEvent);

            return iishfEvent.Id;
        }

        public IPublishedContent? GetTournament(int id)
        {
            var tournament = _contentQuery.ContentAtRoot()
                .DescendantsOrSelfOfType("event")
                .Where(x => x.Id == id).FirstOrDefault();

            return tournament;
        }

        public IPublishedContent? GetTournament(bool isChampionships, string titleEvent, string eventYear)
        {
            var rootContent = _contentQuery.ContentAtRoot().ToList();
            var tournaments = rootContent
                .FirstOrDefault(x => x.Name == "Home")!.Children()?
                .FirstOrDefault(x => x.Name == "Tournaments")!.Children()?
                .FirstOrDefault(x => x.Name.ToLower().Contains(isChampionships ? "championships" : "cup"))!.Children();

            var result = tournaments == null || !tournaments.Any()
                ? null
                : tournaments.FirstOrDefault(x => x.Value<string>("EventShotCode") == titleEvent)?.Children()
                    .FirstOrDefault(x => x.Name == eventYear) ?? null;

            // Fall back to a full search so None Title Events are found regardless of isChampionships
            return result ?? _contentQuery.ContentAtRoot()
                .DescendantsOrSelfOfType("event")
                .FirstOrDefault(x =>
                    x.Name == eventYear &&
                    x.Parent != null &&
                    x.Parent.Value<string>("EventShotCode") == titleEvent);
        }

        public IPublishedContent? GetTournamentTeamByName(string teamName, IPublishedContent tournament)
        {
            var team = tournament.Children().FirstOrDefault(x => x.Name == teamName);
            return team;
        }

        public IPublishedContent? GetTournamentTeamById(int id, IPublishedContent tournament)
        {
            var team = tournament.Children().FirstOrDefault(x => x.Id == id);
            return team;
        }

        public IPublishedContent? GetTournamentTeamByKey(Guid key, IPublishedContent tournament)
        {
            var team = tournament.Children().FirstOrDefault(x => x.Key == key);
            return team;
        }

        public Task UpdateGameWithResults(UpdateTeamScores model, IPublishedContent tournament)
        {
            var gamesToUpdate = new List<IContent>();

            foreach (var finalScore in model.Scores)
            {
                var game = tournament.Children.FirstOrDefault(x => x.Name == finalScore.GameNumber.ToString() && x.ContentType.Alias == "game");
                if (game == null)
                {
                    var exception = new NullReferenceException($"Game number {finalScore.GameNumber} not found");
                    _logger.LogError(exception, "Unable to find game number {gameId}", finalScore.GameNumber);
                    throw exception;
                }

                var gameToUpdate = _contentService.GetById(game.Id);
                if (gameToUpdate == null) continue;

                gameToUpdate.SetValue("homeScore", finalScore.HomeScore);
                gameToUpdate.SetValue("awayScore", finalScore.AwayScore);
                gamesToUpdate.Add(gameToUpdate);
            }

            foreach (var game in gamesToUpdate)
                _contentService.SaveAndPublish(game);

            return Task.CompletedTask;
        }

        public async Task<IContent>? AddGameSheetToGame(IFormFile file, string name, IPublishedContent game)
        {

            string pattern = @"\[(.*?)\]";

            Match match = Regex.Match(name, pattern);
            if (match.Success)
            {
                // This will print the value between the square brackets
                name = match.Groups[1].Value;
            }

            var mediaItem = await CreateMediaAsync(file, $"{game.Parent.Parent.Name}-{game.Parent.Name}");
            var document = _contentService.GetById(game.Id);

            // Ensure the mediaItemId is converted to a UDI
            var media = _contentQuery.Media(mediaItem.Key);
            var udi = Udi.Create(Constants.UdiEntityType.Media, media.Key);
            document.SetValue("gameSheet", udi.ToString());
            _contentService.SaveAndPublish(document);

            return document;
        }

        private async Task<IMedia> CreateMediaAsync(IFormFile file, string directory)
        {
            try
            {
                await using var stream = file.OpenReadStream();
                int folderId = EnsureFolderExists(directory);
                IMedia media = _umbracoMediaService.CreateMedia(file.FileName, folderId,
                Constants.Conventions.MediaTypes.Image);
                media.SetValue(_mediaFileManager, _mediaUrlGeneratorCollection, _shortStringHelper,
                _contentTypeBaseServiceProvider,
                    Constants.Conventions.Media.File, file.FileName, stream);
                _umbracoMediaService.Save(media);
                return media;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "unable to upload media");
                throw;
            }
        }

        public Task CreateEventGame(CreateScheduleGames model, IPublishedContent tournament)
        {
            foreach (var scheduledGame in model.Games)
            {
                var game = _contentService.Create(scheduledGame.GameNumber.ToString(), tournament.Id, "game");
                game?.SetValue("homeTeam", scheduledGame.HomeTeam);
                game?.SetValue("awayTeam", scheduledGame.AwayTeam);
                game?.SetValue("gameNumber", scheduledGame.GameNumber);
                game?.SetValue("scheduleDateTime", scheduledGame.GameDateTime);
                game?.SetValue("group", scheduledGame.Group);
                game?.SetValue("remarks", scheduledGame.Remarks);
                _contentService.SaveAndPublish(game);
            }

            return Task.CompletedTask;
        }

        public Task UpdateEventGame(CreateScheduleGames model, IPublishedContent tournament)
        {
            var gamesToUpdate = new List<IContent>();

            foreach (var scheduledGame in model.Games)
            {
                var publishedGame = tournament.Children.FirstOrDefault(x => x.Name == scheduledGame.GameNumber.ToString() && x.ContentType.Alias == "game");
                if (publishedGame == null) continue;

                var game = _contentService.GetById(publishedGame.Id);
                if (game == null) continue;

                var canUpdate = false;

                if (game.GetValue<string>("remarks") != scheduledGame.Remarks)
                {
                    game.SetValue("remarks", scheduledGame.Remarks);
                    canUpdate = true;
                }

                if (game.GetValue<string>("homeTeam") != scheduledGame.HomeTeam)
                {
                    game.SetValue("homeTeam", scheduledGame.HomeTeam);
                    canUpdate = true;
                }

                if (game.GetValue<string>("awayTeam") != scheduledGame.AwayTeam)
                {
                    game.SetValue("awayTeam", scheduledGame.AwayTeam);
                    canUpdate = true;
                }

                if (canUpdate)
                    gamesToUpdate.Add(game);
            }

            foreach (var game in gamesToUpdate)
                _contentService.SaveAndPublish(game);

            return Task.CompletedTask;
        }

        public IContent CreateEventTeam(Team model, IPublishedContent tournament)
        {
            var team = _contentService.Create(model.TeamName, tournament.Id, "team");
            team?.SetValue("eventTeam", model.TeamName);
            team?.SetValue("countryIso3", model.CountryIso3);
            team?.SetValue("group", model.Group);

            team?.SetValue("teamId", model.TeamId);
            team?.SetValue("nMATeamKey", model.TeamKey);
            team?.SetValue("nmaKey", model.NamKey);

            // Assuming you have a URL and a name for the link
            if (model.TeamUrl != null)
            {
                var linkObject = new
                {
                    name = $"{model.TeamName} Website",
                    url = model.TeamUrl,
                    target = "_blank",
                };

                var linkArray = new[] { linkObject };
                var jsonLinkArray = JsonSerializer.Serialize(linkArray);

                team.SetValue("teamWebsite", jsonLinkArray);
            }

            _contentService.SaveAndPublish(team);

            return team;
        }

        public async Task SetSelectTeamCreator(IPublishedContent team)
        {
            var user = await _memberManager.GetCurrentMemberAsync();
            if (user == null)
            {
                return;
            }

            var tournamentTeam = _contentService.GetById(team.Id);
            if (tournamentTeam == null)
            {
                return;
            }

            var udi = Udi.Create(Constants.UdiEntityType.Member, user.Key);

            tournamentTeam.SetValue("selectTeamCreatedBy", udi);
            _contentService.SaveAndPublish(tournamentTeam);
        }

        public async Task UpdateTeamProperties(string propertyValue, string fieldName, IPublishedContent team)
        {
            await Task.Run(() =>
            {
                if (team.Value<string>(fieldName) == propertyValue)
                {
                    return Task.FromResult(Task.CompletedTask);
                }
                var teamToUpdate = _contentService.GetById(team.Id);
                teamToUpdate?.SetValue(fieldName, propertyValue);
                _contentService.SaveAndPublish(teamToUpdate);
                return Task.CompletedTask;
            });
        }

        public async Task SetTeamItcSubmissionDateFromTeam(IPublishedContent team)
        {
            var user = await _memberManager.GetCurrentMemberAsync();
            if (user == null)
            {
                return;
            }

            var tournamentTeam = _contentService.GetById(team.Id);
            if (tournamentTeam == null)
            {
                return;
            }

            var udi = Udi.Create(Constants.UdiEntityType.Member, user.Key);

            tournamentTeam.SetValue("ITcsubmissionDate", DateTime.UtcNow);
            tournamentTeam.SetValue("ITcsubmitted", true);
            tournamentTeam.SetValue("ITcsubmittedBy", udi);
            _contentService.SaveAndPublish(tournamentTeam);
        }

        public Task UnsubmitItc(IPublishedContent team)
        {
            var tournamentTeam = _contentService.GetById(team.Id);
            if (tournamentTeam == null) return Task.CompletedTask;

            tournamentTeam.SetValue("iTCSubmissionDate", null);
            tournamentTeam.SetValue("iTCSubmitted", false);
            tournamentTeam.SetValue("iTCSubmittedBy", null);
            _contentService.SaveAndPublish(tournamentTeam);

            return Task.CompletedTask;
        }

        public Task CopyItc(IPublishedContent team, bool rejected = false)
        {
            var label = rejected ? "rejected" : "revision";
            var tournamentTeam = _contentService.GetById(team.Id);
            if (tournamentTeam == null) return Task.CompletedTask;

            var newContent = _contentService.Copy(tournamentTeam, tournamentTeam.ParentId, true, true);
            newContent.Name = $"{team.Name} - {label} - {DateTime.Now:yyyyMMdd-HHmmss}";
            _contentService.Save(newContent);

            return Task.CompletedTask;
        }

        public Task SetNmaCheckValue(IEnumerable<RosterApproval> rosterMembers, bool isNma)
        {
            var propertyName = isNma ? "nmaCheck" : "iishfCheck";
            var contentToSave = new List<IContent>();

            foreach (var rosterMember in rosterMembers)
            {
                var rosterMemberContent = _contentService.GetById(rosterMember.Id);
                if (rosterMemberContent == null) continue;

                rosterMemberContent.SetValue(propertyName, rosterMember.Approved);
                rosterMemberContent.SetValue("comments", rosterMember.Comments);
                contentToSave.Add(rosterMemberContent);
            }

            // SaveAndPublish per roster member — Umbraco 12 has no batch publish overload
            foreach (var content in contentToSave)
                _contentService.SaveAndPublish(content);

            return Task.CompletedTask;
        }

        public async Task SetTeamItcNmaApprovalDate(IPublishedContent team)
        {
            var user = await _memberManager.GetCurrentMemberAsync();
            if (user == null)
            {
                return;
            }

            var tournamentTeam = _contentService.GetById(team.Id);
            if (tournamentTeam == null)
            {
                return;
            }

            var udi = Udi.Create(Constants.UdiEntityType.Member, user.Key);

            tournamentTeam.SetValue("nMAApprovedDate", DateTime.UtcNow);
            tournamentTeam.SetValue("iTCNMAApprover", udi);
            _contentService.SaveAndPublish(tournamentTeam);
        }

        public async Task SetTeamItcIISHFApprovalDate(IPublishedContent team)
        {
            var user = await _memberManager.GetCurrentMemberAsync();
            if (user == null)
            {
                return;
            }

            var tournamentTeam = _contentService.GetById(team.Id);
            if (tournamentTeam == null)
            {
                return;
            }

            var udi = Udi.Create(Constants.UdiEntityType.Member, user.Key);

            tournamentTeam.SetValue("iISHFApprovedDate", DateTime.UtcNow);
            tournamentTeam.SetValue("iISHFITCApprover", udi);
            tournamentTeam.SetValue("iTCApproved", true);
            _contentService.SaveAndPublish(tournamentTeam);
        }

        public async Task SetTeamInformationSubmissionDate(IPublishedContent team)
        {
            var user = await _memberManager.GetCurrentMemberAsync();
            if (user == null)
            {
                return;
            }

            var tournamentTeam = _contentService.GetById(team.Id);
            if (tournamentTeam == null)
            {
                return;
            }

            var udi = Udi.Create(Constants.UdiEntityType.Member, user.Key);

            tournamentTeam.SetValue("teamInformationSubmissionDate", DateTime.UtcNow);
            tournamentTeam.SetValue("teamInformationSubmitted", true);
            tournamentTeam.SetValue("teamInformationSubmittedBy", udi);
            _contentService.SaveAndPublish(tournamentTeam);
        }

        public Task ResetTeamInformationSubmission(IPublishedContent team)
        {
            var tournamentTeam = _contentService.GetById(team.Id);
            if (tournamentTeam != null)
            {
                tournamentTeam.SetValue("teamInformationSubmissionDate", null);
                tournamentTeam.SetValue("teamInformationSubmitted", false);
                tournamentTeam.SetValue("teamInformationSubmittedBy", null);
                _contentService.SaveAndPublish(tournamentTeam);
            }
            return Task.CompletedTask;
        }

        public async Task SubmitTeamInformationToHost(IPublishedContent tournament, IPublishedContent nmaTeam, IPublishedContent team)
        {
            // Logos from nma team - done
            // Photo from nma team - done
            // Sponsor from tournament team - done
            // Roster from tournament team - dine
            // Team write up from nma team - done
            // Age group from tournament - done
            // Host information from tournament - done

            var protocol = _httpContextAccessor.HttpContext.Request.Scheme;
            var baseUrl = _httpContextAccessor.HttpContext.Request.Host;

            var sponsorList = nmaTeam.Children.Where(x => x.ContentType.Alias == "sponsor")
                .Select(x => x.Value<IPublishedContent>("sponsorImage").Url().ToString()).ToList();

            var teamPhotoUrl = nmaTeam.Value<IPublishedContent>("teamPhoto");
            var teamLogoUrl = nmaTeam.Value<IPublishedContent>("teamLogo");
            var logos = _umbracoMediaService.GetRootMedia().FirstOrDefault(x => x.Name == "Logos");
            var iishfLogo = _umbracoMediaService.GetPagedChildren(logos.Id, 0, int.MaxValue, out var totalChildren).FirstOrDefault(x => x.Name == "IISHF");

            var value = iishfLogo.Properties[0].Values
                .FirstOrDefault(v => !string.IsNullOrEmpty(v.EditedValue.ToString()) &&
                                     v.EditedValue.ToString().Contains("\"src\"") &&
                                     v.EditedValue.ToString().Contains("iishf"));
            var src = string.Empty;
            if (value != null)
            {
                var jsonDocument = JsonDocument.Parse(value.EditedValue.ToString());
                src = jsonDocument.RootElement.GetProperty("src").GetString();
                // Use the src value as needed
            }

            var sponsors = nmaTeam.Children().Where(x => x.ContentType.Alias == "sponsor");
            var sponsorImages = sponsors
                .Select(sponsor => sponsor.Value<IPublishedContent>("sponsorImage"))
                .Select(logo => new Sponsor()
                {
                    SponsorLogo = new Uri($"{protocol}://{baseUrl}{logo.Url()}"),
                    SponsorName = logo.Name
                })
                .ToList();

            var teamWriteUp = nmaTeam.Value<string>("teamHistory");

            var roster = team.Children().Where(x => x.ContentType.Alias == "roster").ToList();

            var roleOrder = new Dictionary<string, int>
            {
                {"Captain", 11},
                {"Assistant Captain", 12},
                {"Netminder", 13},

                {"Head Coach", 24},
                {"Assistant Coach", 25},
                {"Training Staff", 26},
                {"Equipment Manager", 27},
                {"Physio", 28},
                {"Photographer", 29},
            };

            var sortedRoster = roster
                .OrderBy(player => player.Value<bool>("isBenchOfficial") ? 1 : 0) // First, separate bench officials from players
                .ThenBy(player => roleOrder.ContainsKey(player.Value<string>("role")) ? roleOrder[player.Value<string>("role")] : int.MaxValue)
                .ThenBy(player => player.Value<int>("jerseyNumber"))
                .ThenBy(player => player.Value<bool>("isBenchOfficial") && roleOrder.ContainsKey(player.Value<string>("role")) ? roleOrder[player.Value<string>("role")] : int.MaxValue) // Additional sorting for bench officials by role
                .ToList();

            var rosteredMembers = sortedRoster.Select(x => new Roster()
            {
                Id = x.Id,
                Role = x.Value<string>("role"),
                GivenName = x.Value<string>("firstName"),
                LastName = x.Value<string>("lastName"),
                JerseyNumber = x.Value<int?>("jerseyNumber"),
            }).ToList();

            var ageGroup = tournament.Parent.Value<string>("AgeGroup");

            var sanction = tournament.Value<string>("sanctionNumber");

            var teamInformationSubmissionDate = team.Value<DateTime>("teamInformationSubmissionDate");
            var teamInformationSubmittedBy = team.Value<IPublishedContent>("teamInformationSubmittedBy");
            var submittedByMember = _memberService.GetById(teamInformationSubmittedBy.Id);

            var teamInformation = new TeamInformation()
            {
                Id = team.Id,
                EventReference = sanction,
                AgeGroup = ageGroup,
                Roster = rosteredMembers, // need to map the roster
                TeamName = team.Name,
                TeamWriteUp = teamWriteUp,
                TeamPhoto = new Uri($"{protocol}://{baseUrl}{teamPhotoUrl.Url()}"),
                TeamLogo = new Uri($"{protocol}://{baseUrl}{teamLogoUrl.Url()}"),
                IISHFLogo = new Uri($"{protocol}://{baseUrl}{src}"),
                Sponsors = sponsorImages,
                SubmittedBy = teamInformationSubmittedBy.Name,
                SubmittedDateTime = teamInformationSubmissionDate,
                SubmittedByEmail = submittedByMember.Email
            };

            var eventInformation = new EventInformation
            {
                EventNumber = sanction,
                EventName = tournament.Parent.Name,
                StartDate = tournament.Value<DateTime>("eventStartDate"),
                EndDate = tournament.Value<DateTime>("eventEndDate")
            };

            var hostInformation = new HostInformation
            {
                HostName = tournament.Value<string>("hostContact"),
                EmailAddress = tournament.Value<string>("hostEmail")
            };

            var serviceBusMessage = new SubmittedInformation
            {
                EventInformation = eventInformation,
                TeamInformation = teamInformation,
                HostInformation = hostInformation
            };

            await _messageSender.SendMessage(serviceBusMessage, "team-submission");
        }

        public async Task NotifyTeamOfRejection(IPublishedContent team, IPublishedContent namTeam)
        {
            var user = await _memberManager.GetCurrentMemberAsync();

            if (user == null)
            {
                throw new NullReferenceException("User cannot be null");
            }

            var memberIdOk = int.TryParse(user.Id, out var memberId);
            var member = memberIdOk ? _memberService.GetById(memberId) : null;

            if (member == null)
            {
                _logger.LogWarning("NotifyTeamOfRejection: could not resolve current member. No email sent.");
                return;
            }

            var isNmaApprover = member.GetValue<bool>("nMAITCApprover");
            var isIishfApprover = member.GetValue<bool>("iISHFITCApprover");

            // Build event name from content tree: team -> year -> tournament
            var eventName = $"{team.Parent?.Parent?.Name} {team.Parent?.Name}".Trim();

            if (isNmaApprover)
            {
                var itcSubmittedBy = team.Value<IPublishedContent>("iTCSubmittedBy");
                if (itcSubmittedBy == null)
                {
                    _logger.LogWarning("NotifyTeamOfRejection: iTCSubmittedBy not set on team {TeamKey}. No email sent.", team.Key);
                    return;
                }

                var submittedByUser = _memberService.GetById(itcSubmittedBy.Id);
                if (submittedByUser == null)
                {
                    _logger.LogWarning("NotifyTeamOfRejection: member not found for iTCSubmittedBy id {Id}. No email sent.", itcSubmittedBy.Id);
                    return;
                }

                var itcInfo = new ITCRejection
                {
                    TeamName        = team.Name,
                    SubmittedByName = itcSubmittedBy.Name,
                    IISHFEvent      = eventName,
                    TeamApprover    = new ITCApprover { Name = itcSubmittedBy.Name, Email = submittedByUser.Email },
                    NmaiItcApprover = new ITCApprover { Name = member.Name, Email = member.Email },
                    ItcApprovers = new List<ITCApprover>() { new ITCApprover { Name = submittedByUser.Name, Email = submittedByUser.Email }, new ITCApprover { Name = member.Name, Email = member.Email } }
                };

                var rosterMembers = team.Children()
                    .Where(x => x.ContentType.Alias == "roster" && !string.IsNullOrWhiteSpace(x.Value<string>("comments")))
                    .ToList();

                foreach (var rosterMember in rosterMembers)
                    itcInfo.RejectionReasons.Add($"{rosterMember.Value<string>("playerName")} - {rosterMember.Value<string>("comments")}");

                var nmaTemplate    = _iishfMediaService.GetMediaTemplate("ItcRejectedByNma");
                var nmaTemplateUri = _iishfMediaService.GetTemplateUrl(nmaTemplate);
                await _emailService.SendItcRejectionEmail(itcInfo, nmaTemplateUri);
            }

            if (isIishfApprover)
            {
                var itcSubmittedBy = team.Value<IPublishedContent>("iTCSubmittedBy");
                var nmaApprover    = team.Value<IPublishedContent>("iTCNMAApprover");

                if (itcSubmittedBy == null)
                {
                    _logger.LogWarning("NotifyTeamOfRejection: iTCSubmittedBy not set on team {TeamKey}. No email sent.", team.Key);
                    return;
                }

                var submittedByUser = _memberService.GetById(itcSubmittedBy.Id);
                if (submittedByUser == null)
                {
                    _logger.LogWarning("NotifyTeamOfRejection: member not found for iTCSubmittedBy id {Id}. No email sent.", itcSubmittedBy.Id);
                    return;
                }

                var recipients = new List<ITCApprover>()
                {
                    new ITCApprover{Email = "itc@iishf.com", Name = "IISHF ITC Manager"}
                };

                ITCApprover nmaiItcApprover = null;
                if (nmaApprover != null)
                {
                    var nmaUser = _memberService.GetById(nmaApprover.Id);
                    if (nmaUser != null)
                    {
                        nmaiItcApprover = new ITCApprover { Name = nmaApprover.Name, Email = nmaUser.Email };
                        recipients.Add(nmaiItcApprover);
                    }
                }

                var itcInfo = new ITCRejection
                {
                    TeamName        = team.Name,
                    SubmittedByName = user.Name,
                    IISHFEvent      = eventName,
                    NmaiItcApprover = nmaiItcApprover,
                    ItcApprovers    = recipients
                };

                var rosterMembers = team.Children()
                    .Where(x => x.ContentType.Alias == "roster" && !string.IsNullOrWhiteSpace(x.Value<string>("comments")))
                    .ToList();

                foreach (var rosterMember in rosterMembers)
                    itcInfo.RejectionReasons.Add($"{rosterMember.Value<string>("playerName")} - {rosterMember.Value<string>("comments")}");

                var iishfTemplate    = _iishfMediaService.GetMediaTemplate("ItcRejectedByIISHF");
                var iishfTemplateUri = _iishfMediaService.GetTemplateUrl(iishfTemplate);
                await _emailService.SendItcRejectionEmail(itcInfo, iishfTemplateUri);
            }
        }

        public async Task NotifyNmaApprover(IPublishedContent tournament, IPublishedContent nmaTeam, IPublishedContent team)
        {
            var user = await _memberManager.GetCurrentMemberAsync();
            if (user == null)
            {
                return;
            }


            IPublishedContent nma = _contentQuery.Content(team.Value<Guid>("nmaKey")); ;

            if (nma == null)
            {
                _logger.LogWarning("NotifyNmaApprover: could not resolve NMA for team {TeamName} (key {TeamKey}). No email sent.", team.Name, team.Key);
                return;
            }

            var itcApprovers = await _nmaService.GetNMAITCApprovers(nma.Key);

            var protocol = _httpContextAccessor.HttpContext.Request.Scheme;
            var baseUrl = _httpContextAccessor.HttpContext.Request.Host;
            var route = $"itc";
            var queryString = $"team={team.Key.ToString()}";

            var submittedItcInformation = new SubmittedITCInformation
            {
                ItcApprovers = itcApprovers.ToList(),
                ITCApprovalUri = new Uri($"{protocol}://{baseUrl}/{route}?{queryString}"),
                TeamName = team.Name,
                SubmittedByName = user.Name,
                IISHFEvent = tournament.Parent.Name
            };

            var templateName = "Nmaitcapproval";

            var template = _iishfMediaService.GetMediaTemplate(templateName);
            var templateUri = _iishfMediaService.GetTemplateUrl(template);

            await _emailService.SendItcLinkForApproval(submittedItcInformation, templateUri);

        }

        public async Task NotifyIISHFApprover(IPublishedContent tournament, IPublishedContent nmaTeam, IPublishedContent team)
        {
            var user = await _memberManager.GetCurrentMemberAsync();
            if (user == null)
            {
                return;
            }

            var itcApprovers = await _nmaService.GetIISHFITCApprovers();

            var protocol = _httpContextAccessor.HttpContext.Request.Scheme;
            var baseUrl = _httpContextAccessor.HttpContext.Request.Host;
            var route = $"itc";
            var queryString = $"team={team.Key.ToString()}";

            var submittedItcInformation = new SubmittedITCInformation
            {
                ItcApprovers = itcApprovers.ToList(),
                ITCApprovalUri = new Uri($"{protocol}://{baseUrl}/{route}?{queryString}"),
                TeamName = team.Name,
                SubmittedByName = user.Name,
                IISHFEvent = tournament.Name,
            };

            var templateName = "NmaItcApproved";

            var template = _iishfMediaService.GetMediaTemplate(templateName);
            var templateUri = _iishfMediaService.GetTemplateUrl(template);

            await _emailService.SendItcLinkForApproval(submittedItcInformation, templateUri);
        }

        public async Task<RejectedRosterMembersModel> GetRejectedRosterMembers(int[] playerIds)
        {
            return await Task.Run(async () =>
            {
                var rosterMembers = new List<RejectedRosterMember>();

                foreach (var playerId in playerIds)
                {
                    var content = GetById(playerId);

                    var rosterMember = new RejectedRosterMember
                    {
                        Id = playerId,
                        LicenseNumber = content.Value<string>("licenseNumber"),
                        Name = content.Value<string>("playerName"),
                        Reason = content.Value<string>("comments")
                    };

                    rosterMembers.Add(rosterMember);

                }

                return new RejectedRosterMembersModel
                {
                    RejectedRosterMembers = rosterMembers
                };

            });
        }

        public Task SetItcRejectionReason(IPublishedContent team)
        {
            var rosterMembers = team.Children()
                .Where(x => x.ContentType.Alias == "roster" && !string.IsNullOrWhiteSpace(x.Value<string>("comments")))
                .ToList();

            var comments = rosterMembers
                .Select(x => $"<li>{x.Value<string>("playerName")} - {x.Value<string>("comments")}</li>");

            var teamContent = _contentService.GetById(team.Id);
            if (teamContent == null) return Task.CompletedTask;

            // Fixed: was incorrectly using "<ul>" for both open and close tags
            teamContent.SetValue("iTCRejectionReason", $"<ul>{string.Join(Environment.NewLine, comments)}</ul>");
            _contentService.SaveAndPublish(teamContent);

            return Task.CompletedTask;
        }

        public byte[] GenerateItcAsPdfFile(byte[] itBytes)
        {
            return _fileService.GenerateItcAsPdfFile(itBytes);
        }

        public async Task<byte[]> GenerateItcAsExcelFile(IPublishedContent team, IPublishedContent tournament)
        {
            try
            {
                return await _fileService.GenerateItcAsExcelFile(team, tournament);
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                throw;
            }
        }

        public Task ResetNmaApproval(IPublishedContent team)
        {
            // CopyItc must complete before we reset the team — previously this was
            // wrapped in nested Task.Run calls which caused a race condition where
            // the reset could run before the copy finished.
            CopyItc(team, true);

            var tournamentTeam = _contentService.GetById(team.Id);
            if (tournamentTeam == null) return Task.CompletedTask;

            tournamentTeam.SetValue("iTCSubmissionDate", null);
            tournamentTeam.SetValue("iTCSubmitted", false);
            tournamentTeam.SetValue("iTCSubmittedBy", null);
            tournamentTeam.SetValue("nMAApprovedDate", null);
            tournamentTeam.SetValue("iTCNMAApprover", null);
            tournamentTeam.SetValue("iTCApproved", false);
            _contentService.SaveAndPublish(tournamentTeam);

            return Task.CompletedTask;
        }

        public IPublishedContent GetById(int id)
        {
            return _contentQuery.Content(id);
        }

        private List<IPublishedContent> GetEventTeams(int year, int tournamentId, int teamId)
        {
            var rootContent = _contentQuery.ContentAtRoot().ToList();
            var tournaments = rootContent
                .FirstOrDefault(x => x.Name == "Home")!.Children()?
                .FirstOrDefault(x => x.Name == "Tournaments")!.Children().ToList();

            var cups = tournaments
                .FirstOrDefault(x => x.Name == "European Cups")
                .Children()
                .Select(x => x.Children.FirstOrDefault(x => x.Name == year.ToString()))
                .ToList();

            var championships = tournaments
                .FirstOrDefault(x => x.Name == "European Championships")
                .Children()
                .Select(x => x.Children.FirstOrDefault(x => x.Name == year.ToString()))
                .ToList();

            var selectedEvent = cups.Where(x => x != null).ToList().Concat(championships.Where(x => x != null).ToList())
                .FirstOrDefault(x => x.Id == tournamentId);

            if (selectedEvent == null)
            {
                return new List<IPublishedContent>();
            }

            var team = selectedEvent.Children.Where(x => x.ContentType.Alias == "team").ToList();

            return team;
        }

        public byte[] GetImageByteArray(int mediaId, string filePath)
        {
            // Retrieve the media item
            var mediaItem = _umbracoMediaService.GetById(mediaId);
            if (mediaItem == null) return null;

            // Combine with the root path if it's stored locally
            var fullPath = Path.Combine(_webHostEnvironment.WebRootPath, filePath.TrimStart('/'));

            // Read the file into a byte array
            return System.IO.File.Exists(fullPath) ? System.IO.File.ReadAllBytes(fullPath) : null;
        }

        private int EnsureFolderExists(string folderName)
        {
            // Check if the folder exists
            var existingFolder = _umbracoMediaService.GetRootMedia().FirstOrDefault(x => x.Name == folderName && x.ContentType.Alias == Constants.Conventions.MediaTypes.Folder);

            if (existingFolder != null)
            {
                // Return the existing folder's ID if found
                return existingFolder.Id;
            }

            // If the folder does not exist, create it
            var mediaFolder = _umbracoMediaService.CreateMedia(folderName, Constants.System.Root, Constants.Conventions.MediaTypes.Folder);
            _umbracoMediaService.Save(mediaFolder);

            return mediaFolder.Id; // Return the new folder's ID
        }

        public async Task<ScheduleAndResultsViewModel> GetScheduleAndResults(int year, string titleEvent, int limit, int offset, bool todayOnly = false)
        {
            var model = new ScheduleAndResultsViewModel();

            if (_useCustomTables)
            {
                var tournament = _contentQuery.ContentAtRoot()
                    .DescendantsOrSelfOfType("event")
                    .FirstOrDefault(x =>
                        x.Name == year.ToString() &&
                        x.Parent != null &&
                        x.Parent.Value<string>("EventShotCode") == titleEvent);

                if (tournament == null)
                    return model;

                // Team logos stay in Umbraco; game sheets are Umbraco media too
                var teamLogoLookup = tournament.Children()
                    .Where(x => x.ContentType.Alias == "team")
                    .ToDictionary(
                        t => t.Name ?? string.Empty,
                        t => t.Value<IPublishedContent>("image")?.Url() ?? string.Empty,
                        StringComparer.OrdinalIgnoreCase);

                // Game sheets are stored on Umbraco game nodes — look them up by game number
                var gameNodes = GetContent("game");
                var gameSheetLookup = FilterData(year, titleEvent, gameNodes)
                    .ToDictionary(
                        g => g.Value<int>("gameNumber"),
                        g => g.Value<IPublishedContent>("gameSheet")?.Url() ?? string.Empty);

                string ResolveLogoUrl(string? teamName)
                {
                    if (string.IsNullOrEmpty(teamName)) return string.Empty;
                    if (teamLogoLookup.TryGetValue(teamName, out var url)) return url;
                    var fallback = teamLogoLookup.FirstOrDefault(kv =>
                        kv.Key.Contains(teamName, StringComparison.OrdinalIgnoreCase) ||
                        teamName.Contains(kv.Key, StringComparison.OrdinalIgnoreCase));
                    return fallback.Value ?? string.Empty;
                }

                // Build position lookup — only used when ResolveGroupPositions is true
                var umbracoGroupLookup = teamLogoLookup.Keys
                    .Select(n => tournament.Children()
                        .FirstOrDefault(x => x.ContentType.Alias == "team" &&
                            string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase)))
                    .Where(t => t != null)
                    .ToDictionary(
                        t => t!.Name ?? string.Empty,
                        t => t!.Value<string>("group") ?? string.Empty,
                        StringComparer.OrdinalIgnoreCase);

                var groupRankings = _resolveGroupPositions
                    ? (await _eventDataService.GetGroupRankingsAsync(tournament.Key)).ToList()
                    : new List<IISHF.Core.Infrastructure.Database.Models.GroupRankingRow>();

                var positionLookup = groupRankings
                    .Where(r => r.GroupPlacement.HasValue && r.GroupPlacement > 0)
                    .Select(r =>
                    {
                        var groupName = r.GroupName;
                        if (string.IsNullOrEmpty(groupName) && !string.IsNullOrEmpty(r.TeamName))
                            umbracoGroupLookup.TryGetValue(r.TeamName, out groupName);
                        return (r.GroupPlacement!.Value, GroupName: groupName, r.TeamName);
                    })
                    .Where(r => !string.IsNullOrEmpty(r.GroupName))
                    .GroupBy(r => $"{ToOrdinal(r.Value)} Group {r.GroupName}", StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().TeamName ?? string.Empty, StringComparer.OrdinalIgnoreCase);

                string ResolveTeamName(string? name)
                {
                    if (string.IsNullOrEmpty(name)) return string.Empty;
                    if (!_resolveGroupPositions) return name;
                    if (!positionLookup.TryGetValue(name.Trim(), out var resolved)) return name;
                    return resolved;
                }

                var games = await _eventDataService.GetGameResultsAsync(tournament.Key);

                foreach (var game in games)
                {
                    var homeTeam = ResolveTeamName(game.HomeTeam);
                    var awayTeam = ResolveTeamName(game.AwayTeam);
                    model.ScheduleAndResults.Add(new ScheduleAndResults
                    {
                        HomeTeam        = homeTeam,
                        AwayTeam        = awayTeam,
                        HomeScore       = game.HomeScore?.ToString(),
                        AwayScore       = game.AwayScore?.ToString(),
                        GameNumber      = game.GameNumber,
                        GameDateTime    = game.ScheduledAt ?? DateTime.MinValue,
                        Group           = game.GroupName,
                        Remarks         = game.Remarks,
                        HomeTeamLogoUrl = ResolveLogoUrl(homeTeam),
                        AwayTeamLogoUrl = ResolveLogoUrl(awayTeam),
                        GameSheetUrl    = gameSheetLookup.TryGetValue(game.GameNumber, out var gs) ? gs : string.Empty,
                    });
                }
            }
            else
            {
            var teams = GetContent("game");
            var schedule = FilterData(year, titleEvent, teams);

            foreach (var game in schedule)
            {

                try
                {
                    var homeTeam =
                        game.Parent.Children.FirstOrDefault(x => x.Name == game.Value<string>("homeTeam")) ?? game.Parent.Children.FirstOrDefault(x => x.Name.Trim().Contains(game.Value<string>("homeTeam").Trim()));

                    var awayTeam =
                        game.Parent.Children.FirstOrDefault(x => x.Name == game.Value<string>("awayTeam")) ?? game.Parent.Children.FirstOrDefault(x => x.Name.Trim().Contains(game.Value<string>("awayTeam").Trim()));

                    var homeLogo = homeTeam?.Value<IPublishedContent>("image")?.Url() ?? string.Empty;
                    var awayLogo = awayTeam?.Value<IPublishedContent>("image")?.Url() ?? string.Empty;
                    var gameSheet = game?.Value<IPublishedContent>("gameSheet")?.Url() ?? string.Empty;

                    var gameDateTime = game.Value<DateTime>("scheduleDateTime");

                    var remarks = game.Value<string>("remarks").Split("(").FirstOrDefault();

                    model.ScheduleAndResults.Add(new ScheduleAndResults()
                    {
                        HomeTeam = game.Value<string>("homeTeam"),
                        AwayTeam = game.Value<string>("awayTeam"),
                        HomeScore = game.Value<string>("homeScore"),
                        AwayScore = game.Value<string>("awayScore"),
                        GameNumber = game.Value<int>("gameNumber"),
                        GameDateTime = gameDateTime,
                        Group = game.Value<string>("group"),
                        Remarks = remarks,
                        HomeTeamLogoUrl = homeLogo,
                        AwayTeamLogoUrl = awayLogo,
                        GameSheetUrl = gameSheet
                    });
                }
                catch (Exception)
                {
                    Console.WriteLine($"Game {game.Name} has data issues");
                }
            }
            }

            if (limit > 0)
            {
                var gamesWithScoreTake = Math.Ceiling((double)limit / (double)2);
                var gamesWithoutScoreTake = Math.Floor((double)limit / (double)2);

                var gamesWithScores = model.ScheduleAndResults
                    .Where(g => !string.IsNullOrEmpty(g.HomeScore) && !string.IsNullOrEmpty(g.AwayScore))
                    .OrderByDescending(x => x.GameNumber)
                    .ToList();

                var gamesWithoutScores = model.ScheduleAndResults
                    .Where(g => string.IsNullOrEmpty(g.HomeScore) || string.IsNullOrEmpty(g.AwayScore))
                    .ToList();

                if (gamesWithScores.Count < gamesWithScoreTake && gamesWithoutScores.Count > gamesWithoutScoreTake)
                {
                    var withScoreTakeCount = gamesWithScores.Count;
                    var withoutScoreTakeCount = gamesWithoutScores.Count;
                    var requiredTotal = limit - withScoreTakeCount;

                    gamesWithScores = gamesWithScores.Take(withScoreTakeCount).OrderBy(x => x.GameNumber).ToList();
                    gamesWithoutScores = gamesWithoutScores.Take(requiredTotal).OrderBy(x => x.GameNumber).ToList();
                }

                if (gamesWithScores.Count >= gamesWithScoreTake && gamesWithoutScores.Count > gamesWithoutScoreTake)
                {
                    gamesWithScores = gamesWithScores.Take((int)gamesWithScoreTake).OrderBy(x => x.GameNumber).ToList();
                    gamesWithoutScores = gamesWithoutScores.Take((int)gamesWithoutScoreTake).OrderBy(x => x.GameNumber).ToList();
                }

                if (gamesWithScores.Count >= gamesWithScoreTake && gamesWithoutScores.Count <= gamesWithoutScoreTake)
                {
                    var withScoreTakeCount = gamesWithScores.Count;
                    var withoutScoreTakeCount = gamesWithoutScores.Count;
                    var requiredTotal = limit - withoutScoreTakeCount;

                    gamesWithScores = gamesWithScores.Take(requiredTotal).OrderBy(x => x.GameNumber).ToList();
                    gamesWithoutScores = gamesWithoutScores.Take(withoutScoreTakeCount).OrderBy(x => x.GameNumber).ToList();
                }


                var result = gamesWithScores.Concat(gamesWithoutScores);


                model.ScheduleAndResults = result.OrderBy(x => x.GameNumber).ToList();
            }

            if (todayOnly)
            {
                model.ScheduleAndResults = model.ScheduleAndResults.ToList().Where(x => x.GameDateTime.Date == DateTime.Today.Date).ToList();
            }

            return model;
        }

        public async Task SetTeamsInGroup(GroupInformation model, IPublishedContent tournament)
        {
            foreach (var groupInfo in model.TeamGroups)
            {
                var eventTeam = GetTournamentTeamByName(groupInfo.TeamName, tournament);

                var team = _contentService.GetById(eventTeam.Id);
                if (team == null)
                    continue;

                var groupValue = groupInfo.Group.ToString().ToUpper();
                team.SetValue("Group", groupValue);
                _contentService.SaveAndPublish(team);
            }

            if (_useCustomTables)
            {
                foreach (var groupInfo in model.TeamGroups)
                    await _eventDataService.UpdateTeamGroupAsync(tournament.Key, tournament.Name, groupInfo.TeamName, groupInfo.Group.ToString().ToUpper());
            }
        }

        public async Task LinkNmaTeamToTournamentTeam(IPublishedContent tournament, int teamId, int tournamentTeamId)
        {
            var tournamentTeam = _contentService.GetById(tournamentTeamId);
            var nmaTeam = _contentService.GetById(teamId);

            if (tournament == null || nmaTeam == null)
            {
                throw new ArgumentNullException("NMA or Tournament team cannot be null");
            }

            var nma = _contentQuery.Content(teamId).Parent.Parent;

            tournamentTeam.SetValue("teamId", nmaTeam.Id);
            tournamentTeam.SetValue("nMATeamKey", nmaTeam.Key);
            tournamentTeam.SetValue("nmaKey", nma.Key);

            _contentService.SaveAndPublish(tournamentTeam);
        }

        private static List<IPublishedContent> FilterData(int year, string titleEvent, List<IPublishedContent> rootContent)
        {
            var eventTeams = rootContent.Where(x =>
                    x.Parent != null &&
                    x.Parent.Name == year.ToString() &&
                    x.Parent.Parent != null &&
                    x.Parent.Parent.Value<string>("EventShotCode") == titleEvent)
                .ToList();
            return eventTeams;
        }

        private List<IPublishedContent> GetContent(string type)
        {
            var teams = _contentQuery.ContentAtRoot()
                .DescendantsOrSelfOfType(type)
                .ToList();
            return teams;
        }

        public IPublishedContent? FindTournament(int year, string titleEvent)
        {
            return _contentQuery.ContentAtRoot()
                .DescendantsOrSelfOfType("event")
                .FirstOrDefault(x =>
                    x.Name == year.ToString() &&
                    x.Parent != null &&
                    x.Parent.Value<string>("EventShotCode") == titleEvent);
        }

        private static string ToOrdinal(int n)
        {
            switch (n % 100)
            {
                case 11: case 12: case 13: return n + "th";
            }
            return (n % 10) switch
            {
                1 => n + "st",
                2 => n + "nd",
                3 => n + "rd",
                _ => n + "th"
            };
        }

        public async Task<GroupRankingsViewModel> GetGroupRankingsViewModel(int year, string titleEvent, string group)
        {
            if (_useCustomTables)
            {
                var tournament = FindTournament(year, titleEvent);
                if (tournament == null) return new GroupRankingsViewModel();

                var teamNodes = tournament.Children().Where(x => x.ContentType.Alias == "team").ToList();

                var teamLogoLookup = teamNodes.ToDictionary(
                    t => t.Name ?? string.Empty,
                    t => t.Value<IPublishedContent>("image")?.Url() ?? string.Empty,
                    StringComparer.OrdinalIgnoreCase);

                var groupLookup = teamNodes.ToDictionary(
                    t => t.Name ?? string.Empty,
                    t => t.Value<string>("group") ?? string.Empty,
                    StringComparer.OrdinalIgnoreCase);

                string ResolveLogoUrl(string? teamName)
                {
                    if (string.IsNullOrEmpty(teamName)) return string.Empty;
                    if (teamLogoLookup.TryGetValue(teamName, out var url)) return url;
                    var fallback = teamLogoLookup.FirstOrDefault(kv =>
                        kv.Key.Contains(teamName, StringComparison.OrdinalIgnoreCase) ||
                        teamName.Contains(kv.Key, StringComparison.OrdinalIgnoreCase));
                    return fallback.Value ?? string.Empty;
                }

                string ResolveGroup(string? teamName, string? sqlGroup)
                {
                    if (string.IsNullOrEmpty(teamName)) return sqlGroup ?? string.Empty;
                    if (groupLookup.TryGetValue(teamName, out var grp) && !string.IsNullOrEmpty(grp)) return grp;
                    var fallback = groupLookup.FirstOrDefault(kv =>
                        !string.IsNullOrEmpty(kv.Value) &&
                        (kv.Key.Contains(teamName, StringComparison.OrdinalIgnoreCase) ||
                         teamName.Contains(kv.Key, StringComparison.OrdinalIgnoreCase)));
                    return !string.IsNullOrEmpty(fallback.Value) ? fallback.Value : sqlGroup ?? string.Empty;
                }

                var rankings = (await _eventDataService.GetGroupRankingsAsync(tournament.Key)).ToList();
                var games = (await _eventDataService.GetGameResultsAsync(tournament.Key)).ToList();

                var gameGroupLookup = games
                    .Where(g => !string.IsNullOrEmpty(g.GroupName))
                    .SelectMany(g => new[]
                    {
                        (Team: g.HomeTeam, Group: g.GroupName),
                        (Team: g.AwayTeam, Group: g.GroupName)
                    })
                    .Where(x => !string.IsNullOrEmpty(x.Team))
                    .GroupBy(x => x.Team!, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().Group!, StringComparer.OrdinalIgnoreCase);

                string ResolveGroupName(string? teamName, string? sqlGroup)
                {
                    if (!string.IsNullOrEmpty(sqlGroup)) return sqlGroup;
                    if (!string.IsNullOrEmpty(teamName) && gameGroupLookup.TryGetValue(teamName, out var g)) return g;
                    return string.Empty;
                }

                var teamPlacements = rankings
                    .Select(x => new RankingViewModel
                    {
                        TeamName       = x.TeamName,
                        Group          = ResolveGroup(x.TeamName, ResolveGroupName(x.TeamName, x.GroupName)),
                        TeamLogoUrl    = ResolveLogoUrl(x.TeamName),
                        Games          = x.Games,
                        Wins           = x.Won,
                        Losses         = x.Lost,
                        Ties           = x.Tied,
                        GoalsFor       = x.GoalsFor,
                        GoalsAgainst   = x.GoalsAgainst,
                        Differnce      = x.Difference,
                        TieWeight      = x.TiedWeight ?? 0,
                        Points         = x.Points,
                        GroupPlacement = x.GroupPlacement ?? 0,
                    })
                    .Where(x => !string.IsNullOrWhiteSpace(x.Group))
                    .ToList();

                if (!string.IsNullOrWhiteSpace(group))
                    teamPlacements = teamPlacements
                        .Where(x => string.Equals(x.Group, group, StringComparison.CurrentCultureIgnoreCase))
                        .ToList();

                return new GroupRankingsViewModel { Rankings = teamPlacements };
            }
            else
            {
                var teams = _contentQuery.ContentAtRoot()
                    .DescendantsOrSelfOfType("team")
                    .Where(x =>
                        x.Parent != null && x.Parent.Name == year.ToString() &&
                        x.Parent.Parent != null && x.Parent.Parent.Value<string>("EventShotCode") == titleEvent)
                    .ToList();

                if (!teams.Any()) return new GroupRankingsViewModel();

                var teamPlacements = teams
                    .Where(x => !string.IsNullOrWhiteSpace(x.Value<string>("group")))
                    .Select(x => new RankingViewModel
                    {
                        TeamName       = x.Value<string>("eventTeam"),
                        Group          = x.Value<string>("group"),
                        TeamLogoUrl    = x.Value<IPublishedContent>("image")?.Url() ?? string.Empty,
                        Games          = x.Value<int>("games"),
                        Wins           = x.Value<int>("wins"),
                        Losses         = x.Value<int>("losses"),
                        Ties           = x.Value<int>("tie"),
                        GoalsFor       = x.Value<int>("goalsFor"),
                        GoalsAgainst   = x.Value<int>("goalsAgainst"),
                        Differnce      = x.Value<int>("difference"),
                        TieWeight      = x.Value<decimal>("tieWeight"),
                        Points         = x.Value<int>("points"),
                        GroupPlacement = x.Value<int>("groupPlacement"),
                    }).ToList();

                if (!string.IsNullOrWhiteSpace(group))
                    teamPlacements = teamPlacements
                        .Where(x => string.Equals(x.Group, group, StringComparison.CurrentCultureIgnoreCase))
                        .ToList();

                return new GroupRankingsViewModel { Rankings = teamPlacements };
            }
        }

        public async Task<FinalPlacementsViewModel> GetFinalPlacementsViewModel(int year, string titleEvent)
        {
            if (_useCustomTables)
            {
                var tournament = FindTournament(year, titleEvent);
                if (tournament == null) return new FinalPlacementsViewModel();

                var teamLogoLookup = tournament.Children()
                    .Where(x => x.ContentType.Alias == "team")
                    .ToDictionary(
                        t => t.Name ?? string.Empty,
                        t => t.Value<IPublishedContent>("image")?.Url() ?? string.Empty,
                        StringComparer.OrdinalIgnoreCase);

                string ResolveLogoUrl(string? teamName)
                {
                    if (string.IsNullOrEmpty(teamName)) return string.Empty;
                    if (teamLogoLookup.TryGetValue(teamName, out var url)) return url;
                    var fallback = teamLogoLookup.FirstOrDefault(kv =>
                        kv.Key.Contains(teamName, StringComparison.OrdinalIgnoreCase) ||
                        teamName.Contains(kv.Key, StringComparison.OrdinalIgnoreCase));
                    return fallback.Value ?? string.Empty;
                }

                var placements = (await _eventDataService.GetFinalPlacementsAsync(tournament.Key)).ToList();

                return new FinalPlacementsViewModel
                {
                    TeamPlacements = placements
                        .Where(x => x.FinalRanking > 0)
                        .Select(x => new TeamPlacement
                        {
                            Placement   = x.FinalRanking,
                            Iso3        = x.Iso3,
                            TeamName    = x.TeamName,
                            TeamLogoUrl = ResolveLogoUrl(x.TeamName),
                            EventYear   = year,
                            TitleEvent  = titleEvent,
                        })
                        .OrderBy(x => x.Placement)
                        .ToList()
                };
            }
            else
            {
                var teams = _contentQuery.ContentAtRoot()
                    .DescendantsOrSelfOfType("team")
                    .Where(x =>
                        x.Parent != null && x.Parent.Name == year.ToString() &&
                        x.Parent.Parent != null && x.Parent.Parent.Value<string>("EventShotCode") == titleEvent)
                    .ToList();

                if (!teams.Any()) return new FinalPlacementsViewModel();

                return new FinalPlacementsViewModel
                {
                    TeamPlacements = teams.Select(x => new TeamPlacement
                    {
                        Placement   = x.Value<int>("FinalRanking"),
                        Iso3        = x.Value<string>("countryIso3"),
                        TeamName    = x.Value<string>("eventTeam"),
                        TeamLogoUrl = x.Value<IPublishedContent>("image")?.Url() ?? string.Empty,
                        EventYear   = year,
                        TitleEvent  = titleEvent
                    }).ToList()
                };
            }
        }

        public async Task<PlayerStatisticsViewModel> GetPlayerStatisticsViewModel(int year, string titleEvent, int limit)
        {
            PlayerStatisticsViewModel model;

            if (_useCustomTables)
            {
                var tournament = FindTournament(year, titleEvent);
                if (tournament == null) return new PlayerStatisticsViewModel();

                var teamNodes = tournament.Children().Where(x => x.ContentType.Alias == "team").ToList();

                var teamLogoLookup = teamNodes.ToDictionary(
                    t => t.Name ?? string.Empty,
                    t => t.Value<IPublishedContent>("image")?.Url() ?? string.Empty,
                    StringComparer.OrdinalIgnoreCase);

                var licenseNameLookup = teamNodes
                    .SelectMany(t => t.Children().Where(r => r.ContentType.Alias == "roster"))
                    .Where(r => r.Value("licenseNumber") != null)
                    .GroupBy(r => r.Value("licenseNumber")!.ToString()!.Trim(), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(
                        g => g.Key,
                        g => $"{g.First().Value<string>("firstName")?.Trim()} {g.First().Value<string>("lastName")?.Trim()}".Trim(),
                        StringComparer.OrdinalIgnoreCase);

                string ResolveLogoUrl(string? teamName)
                {
                    if (string.IsNullOrEmpty(teamName)) return string.Empty;
                    if (teamLogoLookup.TryGetValue(teamName, out var url)) return url;
                    var fallback = teamLogoLookup.FirstOrDefault(kv =>
                        kv.Key.Contains(teamName, StringComparison.OrdinalIgnoreCase) ||
                        teamName.Contains(kv.Key, StringComparison.OrdinalIgnoreCase));
                    return fallback.Value ?? string.Empty;
                }

                string ResolvePlayerName(string? sqlName, string? licenseNumber)
                {
                    if (!string.IsNullOrWhiteSpace(sqlName)) return sqlName;
                    if (!string.IsNullOrEmpty(licenseNumber) &&
                        licenseNameLookup.TryGetValue(licenseNumber.Trim(), out var name) &&
                        !string.IsNullOrWhiteSpace(name))
                        return name;
                    return string.Empty;
                }

                var stats = (await _eventDataService.GetPlayerStatisticsAsync(tournament.Key)).ToList();

                model = new PlayerStatisticsViewModel
                {
                    PlayerStatistics = stats
                        .Where(x => x.GamesPlayed > 0)
                        .Select(x => new PlayerStatistics
                        {
                            TeamName    = x.TeamName ?? string.Empty,
                            PlayerName  = ResolvePlayerName(x.PlayerName, x.LicenseNumber),
                            GamesPlayed = x.GamesPlayed,
                            Goals       = x.Goals,
                            Assists     = x.Assists,
                            Penalties   = (int)x.Penalties,
                            TeamLogoUrl = ResolveLogoUrl(x.TeamName),
                        })
                        .OrderByDescending(x => x.Total)
                        .ThenByDescending(x => x.Goals)
                        .ThenByDescending(x => x.Assists)
                        .ThenByDescending(x => x.GamesPlayed)
                        .ThenByDescending(x => x.Penalties)
                        .ThenByDescending(x => x.TeamName)
                        .ToList()
                };
            }
            else
            {
                var teams = _contentQuery.ContentAtRoot()
                    .DescendantsOrSelfOfType("team")
                    .Where(x =>
                        x.Parent != null && x.Parent.Name == year.ToString() &&
                        x.Parent.Parent != null && x.Parent.Parent.Value<string>("EventShotCode") == titleEvent)
                    .ToList();

                if (!teams.Any()) return new PlayerStatisticsViewModel();

                model = new PlayerStatisticsViewModel
                {
                    PlayerStatistics = teams
                        .SelectMany(x => x.Children)
                        .Select(player => new PlayerStatistics
                        {
                            TeamName     = player.Parent.Name,
                            PlayerName   = player.Value<string>("playerName"),
                            Role         = player.Value<string>("role"),
                            JerseyNumber = player.Value<int>("jerseyNumber"),
                            GamesPlayed  = player.Value<int>("gamesPlayed"),
                            Goals        = player.Value<int>("goals"),
                            Assists      = player.Value<int>("assists"),
                            Penalties    = player.Value<int>("penalties"),
                            TeamLogoUrl  = player.Parent.Value<IPublishedContent>("image")?.Url() ?? string.Empty,
                        })
                        .Where(x => x.GamesPlayed > 0)
                        .OrderByDescending(x => x.Total)
                        .ThenByDescending(x => x.Goals)
                        .ThenByDescending(x => x.Assists)
                        .ThenByDescending(x => x.GamesPlayed)
                        .ThenByDescending(x => x.Penalties)
                        .ThenByDescending(x => x.TeamName)
                        .ToList()
                };
            }

            if (limit > 0)
                model.PlayerStatistics = model.PlayerStatistics.Take(limit).ToList();

            return model;
        }

        public PermissionLetters? GetPermissionDocumentsViewModel(int tournamentId, int teamId)
        {
            var tournament = GetTournament(tournamentId);
            if (tournament == null) return null;

            var team = GetTournamentTeamById(teamId, tournament);
            if (team == null) return null;

            var rosterMembers = team.Children().Where(x => x.ContentType.Alias == "roster").ToList();

            return new PermissionLetters
            {
                Permissionletters = team.Children().Where(x => x.ContentType.Alias == "guestPlayerPermission").ToList(),
                Players = rosterMembers.Where(x => !x.Value<bool>("isBenchOfficial")).ToList(),
            };
        }

        public ITCEventInformationViewModel? GetEventInformationViewModel(int id)
        {
            var rootContent = _contentQuery.ContentAtRoot().ToList();
            var tournaments = rootContent
                .FirstOrDefault(x => x.Name == "Home")!.Children()?
                .FirstOrDefault(x => x.Name == "Tournaments")!.Children().ToList();

            var cups = tournaments
                .FirstOrDefault(x => x.Name == "European Cups")
                .Children()
                .Select(x => x.Children.FirstOrDefault(c => c.Name == DateTime.Now.Year.ToString()))
                .ToList();

            var championships = tournaments
                .FirstOrDefault(x => x.Name == "European Championships")
                .Children()
                .Select(x => x.Children.FirstOrDefault(c => c.Name == DateTime.Now.Year.ToString()))
                .ToList();

            var nonTitle = tournaments
                .FirstOrDefault(x => x.Name == "None Title Events")
                .Children()
                .ToList();

            var allEvents = cups.Where(x => x != null)
                .Concat(championships.Where(x => x != null))
                .Concat(nonTitle);

            var selectedEvent = allEvents.FirstOrDefault(x => x.Id == id);
            if (selectedEvent == null) return null;

            var teams = selectedEvent.Children.Where(x => x.ContentType.Alias == "team").ToList();

            return new ITCEventInformationViewModel
            {
                EventName      = selectedEvent.Parent.Name,
                AgeGroup       = selectedEvent.Parent.Value<string>("AgeGroup") ?? selectedEvent.Value<string>("AgeGroup"),
                ShortCode      = selectedEvent.Parent.Value<string>("EventShotCode"),
                EvenLocation   = selectedEvent.Value<string>("venueAddress"),
                EventStartDate = selectedEvent.Value<DateTime>("eventStartDate"),
                EventEndDate   = selectedEvent.Value<DateTime>("eventEndDate"),
                HostingClub    = selectedEvent.Value<string>("hostClub"),
                HostingCountry = selectedEvent.Value<string>("hostCountry"),
                SanctionNumber = selectedEvent.Value<string>("sanctionNumber"),
                IsChampionship = false,
                Teams          = teams.Select(x => x.Name).ToList()
            };
        }

        public IEnumerable<LiveFeedViewModel> GetLiveFeeds(IPublishedContent tournament)
        {
            return tournament.Children()
                .Where(c => c.ContentType.Alias == "liveFeeds")
                .OrderBy(c => c.Value<int>("feedOrder"))
                .Select(c => new LiveFeedViewModel
                {
                    Id = c.Id,
                    Name = System.Text.RegularExpressions.Regex.Replace(c.Name ?? string.Empty, @"\s*\(\d+\)$", string.Empty).Trim(),
                    FeedUrl = c.Value<Umbraco.Cms.Core.Models.Link>("liveFeedUrl")?.Url,
                    LiveFeedDateTime = c.Value<DateTime>("liveFeedDateTime"),
                    FeedOrder = c.Value<int>("feedOrder"),
                    ShowInSite = c.Value<bool>("showInSite")
                });
        }

    }
}
