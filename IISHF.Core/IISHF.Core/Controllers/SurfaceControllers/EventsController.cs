using IISHF.Core.Interfaces;
using IISHF.Core.Models;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Logging;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Web.Website.Controllers;

namespace IISHF.Core.Controllers.SurfaceControllers
{
    [Controller]
    public class EventsController : SurfaceController
    {
        private readonly ITournamentService _tournamentService;

        public EventsController(
            IUmbracoContextAccessor umbracoContextAccessor,
            IUmbracoDatabaseFactory databaseFactory,
            ServiceContext services, AppCaches appCaches,
            IProfilingLogger profilingLogger,
            IPublishedUrlProvider publishedUrlProvider,
            ITournamentService tournamentService)
            : base(umbracoContextAccessor,
                databaseFactory,
                services,
                appCaches,
                profilingLogger,
                publishedUrlProvider)
        {
            _tournamentService = tournamentService;
        }

        [HttpGet]
        public async Task<IActionResult> GetGroupRankings(int year, string titleEvent, string group = "")
        {
            var model = await _tournamentService.GetGroupRankingsViewModel(year, titleEvent, group);
            return PartialView("~/Views/Partials/Events/EventStandings.cshtml", model);
        }

        [HttpGet]
        public async Task<IActionResult> GetSheduleAndResults(int year, string titleEvent, int limit, int offset, bool todayOnly = false)
        {
            var model = await _tournamentService.GetScheduleAndResults(year, titleEvent, limit, offset, todayOnly);
            return PartialView("~/Views/Partials/Events/SchedulAndResults.cshtml", model);
        }

        [HttpGet]
        public async Task<IActionResult> GetPlacements(int year, string titleEvent)
        {
            var model = await _tournamentService.GetFinalPlacementsViewModel(year, titleEvent);
            return PartialView("~/Views/Partials/Events/EventPlacements.cshtml", model);
        }

        [HttpGet]
        public async Task<IActionResult> GetPlacementsThin(int year, string titleEvent)
        {
            var model = await _tournamentService.GetFinalPlacementsViewModel(year, titleEvent);
            return PartialView("~/Views/Partials/Events/EventPlacementsThin.cshtml", model);
        }


        [HttpGet]
        public async Task<IActionResult> GetPlayerStats(int year, string titleEvent, int limit)
        {
            var model = await _tournamentService.GetPlayerStatisticsViewModel(year, titleEvent, limit);
            var view = limit > 0
                ? "~/Views/Partials/Events/PlayerStatisticsThin.cshtml"
                : "~/Views/Partials/Events/PlayerStatistics.cshtml";
            return PartialView(view, model);
        }

        [HttpGet]
        public async Task<IActionResult> GetPlayerStatsThin(int year, string titleEvent, int limit = 5)
        {
            var model = await _tournamentService.GetPlayerStatisticsViewModel(year, titleEvent, limit);
            return PartialView("~/Views/Partials/Events/PlayerStatisticsThin.cshtml", model);
        }

        [HttpGet]
        public IActionResult GetPermissionDocuments(int tournamentId, int teamId)
        {
            var model = _tournamentService.GetPermissionDocumentsViewModel(tournamentId, teamId)
                        ?? new PermissionLetters();
            return PartialView("~/Views/Partials/ITC/GuestPlayerPermissionDocuments.cshtml", model);
        }

        [HttpGet]
        public IActionResult GetEventInformation(int id)
        {
            var model = _tournamentService.GetEventInformationViewModel(id);
            return PartialView("~/Views/Partials/Forms/ITC/EventInformation.cshtml", model);
        }

        [HttpGet]
        public async Task<IActionResult> GetRejectReasons(int[] playerIds)
        {
            var rosterMembers = await _tournamentService.GetRejectedRosterMembers(playerIds);

            return PartialView("~/Views/Partials/ITC/RejectedRostermemberReason.cshtml", rosterMembers);
        }

        [HttpGet]
        public IActionResult GetLiveFeeds(int year, string titleEvent)
        {
            var tournament = _tournamentService.FindTournament(year, titleEvent);

            if (tournament == null)
                return NotFound();

            return Json(_tournamentService.GetLiveFeeds(tournament), new JsonSerializerOptions { WriteIndented = true });
        }
    }
}
