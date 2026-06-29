using Dapper;
using IISHF.Core.Infrastructure.Database.Models;
using IISHF.Core.Interfaces;
using IISHF.Core.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Data;

namespace IISHF.Core.Services.Data
{
    /// <summary>
    /// Stores event operational data directly in custom SQL tables using Dapper
    /// and stored procedures. All methods require tournamentKey (Umbraco GUID) —
    /// this is the partition key that ties every row to its specific event and
    /// prevents any possibility of cross-event data contamination.
    /// </summary>
    public class SqlEventDataService : IEventDataService
    {
        private readonly string _connectionString;
        private readonly ILogger<SqlEventDataService> _logger;

        public SqlEventDataService(IConfiguration configuration, ILogger<SqlEventDataService> logger)
        {
            _connectionString = configuration.GetConnectionString("umbracoDbDSN")
                ?? throw new InvalidOperationException("umbracoDbDSN connection string is not configured");
            _logger = logger;
        }

        private SqlConnection CreateConnection() => new SqlConnection(_connectionString);

        // ── Writes ───────────────────────────────────────────────────────────────

        public async Task UpdateGameScoresAsync(Guid tournamentKey, string tournamentName, UpdateTeamScores model)
        {
            using var connection = CreateConnection();
            await connection.OpenAsync();

            foreach (var score in model.Scores)
            {
                await connection.ExecuteAsync("usp_UpdateGameScore", new
                {
                    TournamentKey = tournamentKey,
                    GameNumber    = score.GameNumber,
                    HomeScore     = score.HomeScore,
                    AwayScore     = score.AwayScore
                }, commandType: CommandType.StoredProcedure);
            }

            _logger.LogInformation(
                "Updated {Count} game scores for tournament {Name} ({Key})",
                model.Scores.Count(), tournamentName, tournamentKey);
        }

        public async Task UpdateGroupRankingAsync(Guid tournamentKey, string tournamentName, Rankings model)
        {
            using var connection = CreateConnection();
            await connection.OpenAsync();

            foreach (var team in model.Ranking)
            {
                await connection.ExecuteAsync("usp_UpsertGroupRanking", new
                {
                    TournamentKey   = tournamentKey,
                    TournamentName  = tournamentName,
                    TeamName        = team.TeamName,
                    GroupName       = (string?)null,
                    Games           = team.Games,
                    Won             = team.Won,
                    Lost            = team.Lost,
                    Tied            = team.Tied,
                    GoalsFor        = team.GoalsFor ?? 0,
                    GoalsAgainst    = team.GoalsAgainst ?? 0,
                    Difference      = team.Diff ?? 0,
                    Points          = team.Points ?? 0,
                    TiedWeight      = team.TieWeight,
                    GroupPlacement  = team.Place
                }, commandType: CommandType.StoredProcedure);
            }

            _logger.LogInformation(
                "Updated {Count} group rankings for tournament {Name} ({Key})",
                model.Ranking.Count(), tournamentName, tournamentKey);
        }

        public async Task UpdatePlayerStatisticsAsync(Guid tournamentKey, string tournamentName, UpdatePlayerStatistics model)
        {
            using var connection = CreateConnection();
            await connection.OpenAsync();

            foreach (var player in model.PlayerStatistics)
            {
                await connection.ExecuteAsync("usp_UpsertPlayerStatistic", new
                {
                    TournamentKey  = tournamentKey,
                    TournamentName = tournamentName,
                    LicenseNumber  = player.License,
                    PlayerName     = player.PlayerName,
                    TeamName       = player.TeamName,
                    Goals          = player.Goals,
                    Assists        = player.Assists,
                    Penalties      = player.Penalties,
                    GamesPlayed    = player.GamesPlayed
                }, commandType: CommandType.StoredProcedure);
            }

            _logger.LogInformation(
                "Updated {Count} player statistics for tournament {Name} ({Key})",
                model.PlayerStatistics.Count(), tournamentName, tournamentKey);
        }

        public async Task UpdateFinalPlacementAsync(Guid tournamentKey, string tournamentName, TeamPlacements model)
        {
            using var connection = CreateConnection();
            await connection.OpenAsync();

            foreach (var placement in model.Placements)
            {
                await connection.ExecuteAsync("usp_UpsertFinalPlacement", new
                {
                    TournamentKey  = tournamentKey,
                    TournamentName = tournamentName,
                    TeamName       = placement.TeamName,
                    FinalRanking   = placement.Placement,
                    Iso3           = placement.Iso3
                }, commandType: CommandType.StoredProcedure);
            }

            _logger.LogInformation(
                "Updated {Count} final placements for tournament {Name} ({Key})",
                model.Placements.Count(), tournamentName, tournamentKey);
        }

        public async Task UpsertScheduleGameAsync(Guid tournamentKey, string tournamentName, CreateScheduleGames model)
        {
            using var connection = CreateConnection();
            await connection.OpenAsync();

            foreach (var game in model.Games)
            {
                await connection.ExecuteAsync("usp_UpsertEventGame", new
                {
                    TournamentKey  = tournamentKey,
                    TournamentName = tournamentName,
                    GameNumber     = game.GameNumber,
                    HomeTeam       = game.HomeTeam,
                    AwayTeam       = game.AwayTeam,
                    HomeScore      = (int?)null,
                    AwayScore      = (int?)null,
                    ScheduledAt    = game.GameDateTime,
                    GroupName      = game.Group,
                    Remarks        = game.Remarks
                }, commandType: CommandType.StoredProcedure);
            }
        }

        public async Task UpdateTeamGroupAsync(Guid tournamentKey, string tournamentName, string teamName, string groupName)
        {
            using var connection = CreateConnection();
            await connection.OpenAsync();

            await connection.ExecuteAsync(
                "UPDATE TournamentTeams SET [Group] = @GroupName, UpdatedAt = GETUTCDATE() WHERE TournamentKey = @TournamentKey AND TeamName = @TeamName",
                new { TournamentKey = tournamentKey, TeamName = teamName, GroupName = groupName });

            await connection.ExecuteAsync(
                @"MERGE GroupRankings AS target
                  USING (SELECT @TournamentKey AS TournamentKey, @TeamName AS TeamName) AS source
                      ON target.TournamentKey = source.TournamentKey AND target.TeamName = source.TeamName
                  WHEN MATCHED THEN
                      UPDATE SET GroupName = @GroupName, UpdatedAt = GETUTCDATE()
                  WHEN NOT MATCHED THEN
                      INSERT (TournamentKey, TournamentName, TeamName, GroupName, Games, Won, Lost, Tied, GoalsFor, GoalsAgainst, Difference, Points)
                      VALUES (@TournamentKey, @TournamentName, @TeamName, @GroupName, 0, 0, 0, 0, 0, 0, 0, 0);",
                new { TournamentKey = tournamentKey, TournamentName = tournamentName, TeamName = teamName, GroupName = groupName });
        }

        // ── Reads ─────────────────────────────────────────────────────────────────

        public async Task<IEnumerable<EventGameRow>> GetGameResultsAsync(Guid tournamentKey)
        {
            using var connection = CreateConnection();
            return await connection.QueryAsync<EventGameRow>("usp_GetEventGames",
                new { TournamentKey = tournamentKey },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<IEnumerable<GroupRankingRow>> GetGroupRankingsAsync(Guid tournamentKey)
        {
            using var connection = CreateConnection();
            return await connection.QueryAsync<GroupRankingRow>("usp_GetGroupRankings",
                new { TournamentKey = tournamentKey },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<IEnumerable<PlayerStatRow>> GetPlayerStatisticsAsync(Guid tournamentKey)
        {
            using var connection = CreateConnection();
            return await connection.QueryAsync<PlayerStatRow>("usp_GetPlayerStatistics",
                new { TournamentKey = tournamentKey },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<IEnumerable<FinalPlacementRow>> GetFinalPlacementsAsync(Guid tournamentKey)
        {
            using var connection = CreateConnection();
            return await connection.QueryAsync<FinalPlacementRow>("usp_GetFinalPlacements",
                new { TournamentKey = tournamentKey },
                commandType: CommandType.StoredProcedure);
        }
    }
}
