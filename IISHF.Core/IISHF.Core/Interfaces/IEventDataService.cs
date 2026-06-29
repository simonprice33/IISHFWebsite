using IISHF.Core.Infrastructure.Database.Models;
using IISHF.Core.Models;

namespace IISHF.Core.Interfaces
{
    /// <summary>
    /// Abstraction over event operational data (scores, rankings, stats, placements).
    ///
    /// All methods take tournamentKey (the Umbraco content node GUID) as the first
    /// parameter. This GUID is the sole partition key across all four tables — every
    /// read and write is scoped to exactly one event, enforced by composite UNIQUE
    /// constraints at the database level.
    ///
    /// Two implementations:
    ///   UmbracoEventDataService — writes through Umbraco content pipeline (legacy)
    ///   SqlEventDataService     — writes directly to custom SQL tables via Dapper
    ///
    /// Controlled by EventDataStore:UseCustomTables in appsettings.json.
    /// </summary>
    public interface IEventDataService
    {
        // ── Writes ──────────────────────────────────────────────────────────────

        Task UpdateGameScoresAsync(Guid tournamentKey, string tournamentName, UpdateTeamScores model);

        Task UpdateGroupRankingAsync(Guid tournamentKey, string tournamentName, Rankings model);

        Task UpdatePlayerStatisticsAsync(Guid tournamentKey, string tournamentName, UpdatePlayerStatistics model);

        Task UpdateFinalPlacementAsync(Guid tournamentKey, string tournamentName, TeamPlacements model);

        Task UpsertScheduleGameAsync(Guid tournamentKey, string tournamentName, CreateScheduleGames model);

        Task UpdateTeamGroupAsync(Guid tournamentKey, string tournamentName, string teamName, string groupName);

        // ── Reads ───────────────────────────────────────────────────────────────

        Task<IEnumerable<EventGameRow>> GetGameResultsAsync(Guid tournamentKey);

        Task<IEnumerable<GroupRankingRow>> GetGroupRankingsAsync(Guid tournamentKey);

        Task<IEnumerable<PlayerStatRow>> GetPlayerStatisticsAsync(Guid tournamentKey);

        Task<IEnumerable<FinalPlacementRow>> GetFinalPlacementsAsync(Guid tournamentKey);
    }
}
