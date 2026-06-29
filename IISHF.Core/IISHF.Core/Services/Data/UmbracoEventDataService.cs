using IISHF.Core.Infrastructure.Database.Models;
using IISHF.Core.Interfaces;
using IISHF.Core.Models;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace IISHF.Core.Services.Data
{
    /// <summary>
    /// Legacy implementation — delegates to existing Umbraco content services.
    /// tournamentKey is used to look up the Umbraco content node, ensuring
    /// all writes go to the correct event's content tree.
    /// Active when EventDataStore:UseCustomTables = false.
    /// </summary>
    public class UmbracoEventDataService : IEventDataService
    {
        private readonly IEventResultsService _eventResultsService;
        private readonly ITournamentService _tournamentService;
        private readonly IPublishedContentQuery _contentQuery;
        private readonly ILogger<UmbracoEventDataService> _logger;

        public UmbracoEventDataService(
            IEventResultsService eventResultsService,
            ITournamentService tournamentService,
            IPublishedContentQuery contentQuery,
            ILogger<UmbracoEventDataService> logger)
        {
            _eventResultsService = eventResultsService;
            _tournamentService   = tournamentService;
            _contentQuery        = contentQuery;
            _logger              = logger;
        }

        private IPublishedContent? GetTournament(Guid tournamentKey)
            => _contentQuery.Content(tournamentKey);

        // ── Writes ───────────────────────────────────────────────────────────────

        public Task UpdateGameScoresAsync(Guid tournamentKey, string tournamentName, UpdateTeamScores model)
        {
            var tournament = GetTournament(tournamentKey);
            if (tournament == null)
            {
                _logger.LogWarning("Tournament {Key} ({Name}) not found for score update", tournamentKey, tournamentName);
                return Task.CompletedTask;
            }
            return _tournamentService.UpdateGameWithResults(model, tournament);
        }

        public Task UpdateGroupRankingAsync(Guid tournamentKey, string tournamentName, Rankings model)
        {
            var tournament = GetTournament(tournamentKey);
            if (tournament == null)
            {
                _logger.LogWarning("Tournament {Key} ({Name}) not found for ranking update", tournamentKey, tournamentName);
                return Task.CompletedTask;
            }
            _eventResultsService.UpdateGroupRanking(model, tournament);
            return Task.CompletedTask;
        }

        public Task UpdatePlayerStatisticsAsync(Guid tournamentKey, string tournamentName, UpdatePlayerStatistics model)
        {
            var tournament = GetTournament(tournamentKey);
            if (tournament == null)
            {
                _logger.LogWarning("Tournament {Key} ({Name}) not found for statistics update", tournamentKey, tournamentName);
                return Task.CompletedTask;
            }
            return _eventResultsService.UpdatePlayerStatistics(model, tournament);
        }

        public Task UpdateFinalPlacementAsync(Guid tournamentKey, string tournamentName, TeamPlacements model)
        {
            var tournament = GetTournament(tournamentKey);
            if (tournament == null)
            {
                _logger.LogWarning("Tournament {Key} ({Name}) not found for placement update", tournamentKey, tournamentName);
                return Task.CompletedTask;
            }
            _eventResultsService.UpdateFinalPlacement(model, tournament);
            return Task.CompletedTask;
        }

        public Task UpsertScheduleGameAsync(Guid tournamentKey, string tournamentName, CreateScheduleGames model)
        {
            var tournament = GetTournament(tournamentKey);
            if (tournament == null) return Task.CompletedTask;
            return _tournamentService.UpdateEventGame(model, tournament);
        }

        public Task UpdateTeamGroupAsync(Guid tournamentKey, string tournamentName, string teamName, string groupName)
            => Task.CompletedTask;

        // ── Reads ─────────────────────────────────────────────────────────────────
        // In Umbraco mode, reads come from the published content cache.
        // These return empty — callers use GetScheduleAndResults / published content.

        public Task<IEnumerable<EventGameRow>> GetGameResultsAsync(Guid tournamentKey)
            => Task.FromResult(Enumerable.Empty<EventGameRow>());

        public Task<IEnumerable<GroupRankingRow>> GetGroupRankingsAsync(Guid tournamentKey)
            => Task.FromResult(Enumerable.Empty<GroupRankingRow>());

        public Task<IEnumerable<PlayerStatRow>> GetPlayerStatisticsAsync(Guid tournamentKey)
            => Task.FromResult(Enumerable.Empty<PlayerStatRow>());

        public Task<IEnumerable<FinalPlacementRow>> GetFinalPlacementsAsync(Guid tournamentKey)
            => Task.FromResult(Enumerable.Empty<FinalPlacementRow>());
    }
}
