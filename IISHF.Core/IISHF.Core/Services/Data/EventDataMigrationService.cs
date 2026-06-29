using Dapper;
using IISHF.Core.Interfaces;
using IISHF.Core.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Data;
using IISHF.Core.Infrastructure.Database.Models;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Extensions;

namespace IISHF.Core.Services.Data
{
    public class MigrationResult
    {
        public Guid TournamentKey { get; set; }
        public string TournamentName { get; set; } = string.Empty;
        public int GamesCount { get; set; }
        public int RankingsCount { get; set; }
        public int StatisticsCount { get; set; }
        public int PlacementsCount { get; set; }
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public class MigrationSummary
    {
        public int TournamentsProcessed { get; set; }
        public int TournamentsSucceeded { get; set; }
        public int TournamentsFailed { get; set; }
        public int TotalGames { get; set; }
        public int TotalRankings { get; set; }
        public int TotalStatistics { get; set; }
        public int TotalPlacements { get; set; }
        public List<MigrationResult> Results { get; set; } = new();
        public DateTime CompletedAt { get; set; }
    }

    public interface IEventDataMigrationService
    {
        Task<MigrationSummary> MigrateAllTournamentsAsync(CancellationToken cancellationToken = default);
        Task<MigrationResult> MigrateTournamentAsync(Guid tournamentKey, CancellationToken cancellationToken = default);
        Task<IEnumerable<MigrationResult>> GetMigrationStatusAsync();
    }

    /// <summary>
    /// Reads event operational data from Umbraco's content tree and writes it
    /// to custom SQL tables. The Umbraco content node GUID is used as the
    /// partition key in all SQL tables — the same GUID that Umbraco assigned
    /// when the content was created. This is what ties Umbraco data to SQL data.
    ///
    /// Safe to run multiple times — all SQL writes are MERGE (upsert) operations.
    /// </summary>
    public class EventDataMigrationService : IEventDataMigrationService
    {
        private readonly IPublishedContentQuery _contentQuery;
        private readonly SqlEventDataService _sqlService;
        private readonly SqlTournamentDataService _tournamentService;
        private readonly string _connectionString;
        private readonly ILogger<EventDataMigrationService> _logger;

        public EventDataMigrationService(
            IPublishedContentQuery contentQuery,
            SqlEventDataService sqlService,
            SqlTournamentDataService tournamentService,
            IConfiguration configuration,
            ILogger<EventDataMigrationService> logger)
        {
            _contentQuery      = contentQuery;
            _sqlService        = sqlService;
            _tournamentService = tournamentService;
            _connectionString  = configuration.GetConnectionString("umbracoDbDSN")!;
            _logger            = logger;
        }

        public async Task<MigrationSummary> MigrateAllTournamentsAsync(CancellationToken cancellationToken = default)
        {
            var summary = new MigrationSummary();
            var tournaments = GetAllTournaments();

            _logger.LogInformation("Starting migration of {Count} tournaments", tournaments.Count);

            foreach (var tournament in tournaments)
            {
                if (cancellationToken.IsCancellationRequested) break;

                // Each tournament is identified by its Umbraco GUID — the same key
                // used as the partition key in all SQL tables
                var result = await MigrateTournamentAsync(tournament.Key, cancellationToken);
                summary.Results.Add(result);
                summary.TournamentsProcessed++;

                if (result.Success)
                {
                    summary.TournamentsSucceeded++;
                    summary.TotalGames       += result.GamesCount;
                    summary.TotalRankings    += result.RankingsCount;
                    summary.TotalStatistics  += result.StatisticsCount;
                    summary.TotalPlacements  += result.PlacementsCount;
                }
                else
                {
                    summary.TournamentsFailed++;
                }
            }

            summary.CompletedAt = DateTime.UtcNow;
            _logger.LogInformation(
                "Migration complete. {Succeeded}/{Total} tournaments. Games: {G}, Rankings: {R}, Stats: {S}, Placements: {P}",
                summary.TournamentsSucceeded, summary.TournamentsProcessed,
                summary.TotalGames, summary.TotalRankings, summary.TotalStatistics, summary.TotalPlacements);

            return summary;
        }

        public async Task<MigrationResult> MigrateTournamentAsync(Guid tournamentKey, CancellationToken cancellationToken = default)
        {
            var result = new MigrationResult { TournamentKey = tournamentKey };

            try
            {
                // Look up by GUID — this is the same GUID stored in all SQL tables
                var tournament = _contentQuery.Content(tournamentKey);
                if (tournament == null)
                {
                    result.Success      = false;
                    result.ErrorMessage = $"Tournament {tournamentKey} not found in Umbraco content";
                    return result;
                }

                result.TournamentName = tournament.Name;
                _logger.LogInformation("Migrating {Name} (Key: {Key})", tournament.Name, tournamentKey);

                // Migrate tournament event metadata
                await MigrateTournamentEventAsync(tournament, cancellationToken);

                result.GamesCount = await MigrateGamesAsync(tournamentKey, tournament.Name, tournament, cancellationToken);

                var (rankings, placements, stats) = await MigrateTeamDataAsync(tournamentKey, tournament.Name, tournament, cancellationToken);
                result.RankingsCount   = rankings;
                result.PlacementsCount = placements;
                result.StatisticsCount = stats;
                result.Success         = true;

                await LogMigrationAsync(result);
            }
            catch (Exception ex)
            {
                result.Success      = false;
                result.ErrorMessage = ex.Message;
                _logger.LogError(ex, "Failed to migrate tournament {Key}", tournamentKey);
                await LogMigrationAsync(result);
            }

            return result;
        }

        /// <summary>
        /// Umbraco returns DateTime.MinValue for empty date fields.
        /// SQL Server minimum is 1753-01-01 — anything below that must be null.
        /// </summary>
        private static DateTime? SafeDate(DateTime? value)
        {
            var minSqlDate = new DateTime(1753, 1, 1);
            if (value == null || value.Value <= minSqlDate)
                return null;
            return value;
        }

        private async Task MigrateTournamentEventAsync(IPublishedContent tournament, CancellationToken ct)
        {
            // Determine category and year from content tree position
            // Structure: Home → Tournaments → [Category] → [TitleEvent] → [Year]
            var yearName  = tournament.Name;
            var titleNode = tournament.Parent;   // e.g. "U13 European Cup"
            var category  = titleNode?.Parent?.Name; // e.g. "European Cups"

            if (!int.TryParse(yearName, out var eventYear))
                eventYear = DateTime.Now.Year;

            await _tournamentService.UpsertTournamentEventAsync(new TournamentEventRow
            {
                TournamentKey   = tournament.Key,
                TournamentName  = titleNode?.Name ?? tournament.Name,
                SanctionNumber  = tournament.Value<string>("sanctionNumber"),
                EventYear       = eventYear,
                Category        = category,
                AgeGroup        = tournament.Value<string>("ageGroup"),
                TitleEvent      = tournament.Value<string>("EventShotCode"),
                IsChampionships = category?.Contains("Championship", StringComparison.OrdinalIgnoreCase) ?? false,
                EventStartDate  = SafeDate(tournament.Value<DateTime?>("eventStartDate")),
                EventEndDate    = SafeDate(tournament.Value<DateTime?>("eventEndDate")),
                HostClub        = tournament.Value<string>("hostClub"),
                HostContact     = tournament.Value<string>("hostContact"),
                HostPhoneNumber = tournament.Value<string>("hostPhoneNumber"),
                HostEmail       = tournament.Value<string>("hostEmail"),
                VenueName       = tournament.Value<string>("venueName"),
                VenueAddress    = tournament.Value<string>("venueAddress"),
                RinkLength      = tournament.Value<decimal?>("rinkSizeLength"),
                RinkWidth       = tournament.Value<decimal?>("rinkSizeWidth"),
                RinkFloor       = tournament.Value<string>("rinkFloor")
            });

            // Migrate teams and rosters
            var teams = tournament.Children().Where(x => x.ContentType.Alias == "team").ToList();
            foreach (var team in teams)
            {
                var nmaKey     = team.Value<Guid?>("nmaKey") ?? team.Value<Guid?>("nMAKey");
                var nmaNode    = nmaKey.HasValue ? _contentQuery.Content(nmaKey.Value) : null;
                var nmaTeamKey = Guid.TryParse(team.Value<string>("nMATeamKey"), out var ntk) ? ntk : (Guid?)null;

                await _tournamentService.UpsertTournamentTeamAsync(new TournamentTeamRow
                {
                    TournamentKey    = tournament.Key,
                    TournamentName   = titleNode?.Name ?? tournament.Name,
                    TeamKey          = team.Key,
                    TeamName         = team.Name,
                    NmaTeamKey       = nmaTeamKey,
                    NmaTeamId        = team.Value<int?>("teamId"),
                    NmaKey           = nmaKey,
                    NmaName          = nmaNode?.Name,
                    CountryIso3      = team.Value<string>("countryIso3"),
                    Group            = team.Value<string>("group"),
                    JerseyOneColour  = team.Value<string>("jerseyOneColour"),
                    JerseyTwoColour  = team.Value<string>("jerseyTwoColour"),
                    TeamSignatory    = team.Value<string>("teamSignatory"),
                    ItcSubmitted     = team.Value<bool>("iTCSubmitted"),
                    ItcSubmissionDate = SafeDate(team.Value<DateTime?>("iTCSubmissionDate")),
                    NmaApprovedDate  = SafeDate(team.Value<DateTime?>("nMAApprovedDate")),
                    IishfApprovedDate = SafeDate(team.Value<DateTime?>("iISHFApprovedDate")),
                    ItcApproved      = team.Value<bool>("iTCApproved"),
                    ItcRejectionReason = team.Value<string>("iTCRejectionReason"),
                    TeamInfoSubmitted = team.Value<bool>("teamInformationSubmitted"),
                    TeamInfoSubmissionDate = SafeDate(team.Value<DateTime?>("teamInformationSubmissionDate")),
                    LastReminderSent = SafeDate(team.Value<DateTime?>("lastTeamInformationReminderSent"))
                });

                // Migrate roster members
                var rosterMembers = team.Children()
                    .Where(x => x.ContentType.Alias == "roster")
                    .ToList();

                foreach (var member in rosterMembers)
                {
                    var dobRaw = member.Value<string>("dateOfBirth");
                    DateTime? dob = SafeDate(DateTime.TryParse(dobRaw, out var parsedDob) ? parsedDob : null);

                    await _tournamentService.UpsertRosterMemberAsync(new RosterMemberRow
                    {
                        TournamentKey   = tournament.Key,
                        TournamentName  = titleNode?.Name ?? tournament.Name,
                        TeamKey         = team.Key,
                        TeamName        = team.Name,
                        RosterMemberKey = member.Key,
                        LicenseNumber   = member.Value<string>("licenseNumber"),
                        FirstName       = member.Value<string>("firstName"),
                        LastName        = member.Value<string>("lastName"),
                        PlayerName      = member.Value<string>("playerName") ?? member.Name,
                        DateOfBirth     = dob,
                        Gender          = member.Value<string>("gender"),
                        Nationality     = member.Value<string>("nationality"),
                        Iso3            = member.Value<string>("iso3"),
                        Role            = member.Value<string>("role"),
                        JerseyNumber    = member.Value<int?>("jerseyNumber"),
                        IsBenchOfficial = member.Value<bool>("isBenchOfficial"),
                        IsGuest         = member.Value<bool>("isGuest"),
                        NmaCheck        = member.Value<bool>("nmaCheck"),
                        IishfCheck      = member.Value<bool>("iishfCheck"),
                        Comments        = member.Value<string>("comments")
                    });
                }
            }

            _logger.LogInformation("Migrated tournament structure: {Name} ({Teams} teams)", tournament.Name, teams.Count);
        }

        private async Task<int> MigrateGamesAsync(
            Guid tournamentKey, string tournamentName,
            IPublishedContent tournament, CancellationToken ct)
        {
            var games = tournament.Children()
                .Where(x => x.ContentType.Alias == "game")
                .ToList();

            if (!games.Any()) return 0;

            // Upsert schedule — uses tournamentKey as partition key
            var scheduleModel = new CreateScheduleGames
            {
                Games = games.Select(g => new ScheduleGame
                {
                    GameNumber   = g.Value<int>("gameNumber"),
                    HomeTeam     = g.Value<string>("homeTeam") ?? string.Empty,
                    AwayTeam     = g.Value<string>("awayTeam") ?? string.Empty,
                    GameDateTime = SafeDate(g.Value<DateTime?>("scheduleDateTime")),
                    Group        = g.Value<string>("group") ?? string.Empty,
                    Remarks      = g.Value<string>("remarks") ?? string.Empty
                }).ToList()
            };

            await _sqlService.UpsertScheduleGameAsync(tournamentKey, tournamentName, scheduleModel);

            // Upsert scores for played games
            var scores = games
                .Where(g => g.Value<int?>("homeScore").HasValue || g.Value<int?>("awayScore").HasValue)
                .Select(g => new UpdateTeamScore
                {
                    GameNumber = g.Value<int>("gameNumber"),
                    HomeScore  = g.Value<int?>("homeScore"),
                    AwayScore  = g.Value<int?>("awayScore")
                })
                .ToList();

            if (scores.Any())
                await _sqlService.UpdateGameScoresAsync(tournamentKey, tournamentName,
                    new UpdateTeamScores { Scores = scores });

            _logger.LogInformation("Migrated {Count} games for {Name}", games.Count, tournamentName);
            return games.Count;
        }

        private async Task<(int rankings, int placements, int statistics)> MigrateTeamDataAsync(
            Guid tournamentKey, string tournamentName,
            IPublishedContent tournament, CancellationToken ct)
        {
            var teams = tournament.Children()
                .Where(x => x.ContentType.Alias == "team")
                .ToList();

            if (!teams.Any()) return (0, 0, 0);

            // Rankings
            var rankingItems = teams
                .Where(t => t.Value<int?>("games").HasValue || t.Value<int?>("points").HasValue)
                .Select(t => new Ranking
                {
                    TeamName     = t.Name,
                    Games        = t.Value<int>("games").ToString(),
                    Won          = t.Value<int>("wins"),
                    Tied         = t.Value<int>("tie"),
                    Lost         = t.Value<int>("losses"),
                    GoalsFor     = t.Value<int?>("goalsFor"),
                    GoalsAgainst = t.Value<int?>("goalsAgainst"),
                    Diff         = t.Value<int?>("difference"),
                    Points       = t.Value<int?>("points"),
                    TieWeight    = t.Value<decimal?>("tiedWeight"),
                    Place        = t.Value<int>("groupPlacement")
                })
                .ToList();

            if (rankingItems.Any())
                await _sqlService.UpdateGroupRankingAsync(tournamentKey, tournamentName,
                    new Rankings { Ranking = rankingItems });

            // Final placements
            var placementItems = teams
                .Where(t => t.Value<int>("finalRanking") > 0)
                .Select(t => new TeamPlacement
                {
                    TeamName  = t.Name,
                    Placement = t.Value<int>("finalRanking")
                })
                .ToList();

            if (placementItems.Any())
                await _sqlService.UpdateFinalPlacementAsync(tournamentKey, tournamentName,
                    new TeamPlacements { Placements = placementItems });

            // Player statistics
            var allStats = new List<PlayerStatistics>();
            foreach (var team in teams)
            {
                var rosterMembers = team.Children()
                    .Where(x => x.ContentType.Alias == "roster" &&
                        (x.Value<int>("goals") > 0 || x.Value<int>("assists") > 0 || x.Value<int>("gamesPlayed") > 0))
                    .ToList();

                allStats.AddRange(rosterMembers.Select(r => new PlayerStatistics
                {
                    TeamName    = team.Name,
                    License     = r.Value<string>("licenseNumber") ?? string.Empty,
                    PlayerName  = r.Value<string>("playerName") ?? r.Name,
                    Goals       = r.Value<int>("goals"),
                    Assists     = r.Value<int>("assists"),
                    Penalties   = r.Value<decimal>("penalties"),
                    GamesPlayed = r.Value<int>("gamesPlayed")
                }));
            }

            if (allStats.Any())
                await _sqlService.UpdatePlayerStatisticsAsync(tournamentKey, tournamentName,
                    new UpdatePlayerStatistics { PlayerStatistics = allStats });

            _logger.LogInformation(
                "Migrated {Teams} teams — {R} rankings, {P} placements, {S} stats for {Name}",
                teams.Count, rankingItems.Count, placementItems.Count, allStats.Count, tournamentName);

            return (rankingItems.Count, placementItems.Count, allStats.Count);
        }

        private List<IPublishedContent> GetAllTournaments()
        {
            var tournaments = new List<IPublishedContent>();

            try
            {
                var root = _contentQuery.ContentAtRoot()
                    .FirstOrDefault(x => x.Name == "Home");
                if (root == null) return tournaments;

                var tournamentContainer = root.Children()
                    .FirstOrDefault(x => x.Name == "Tournaments");
                if (tournamentContainer == null) return tournaments;

                foreach (var tournamentType in tournamentContainer.Children()
                    .Where(x => x.ContentType.Alias != "noneTitleEvents"))
                {
                    foreach (var ageGroup in tournamentType.Children())
                        tournaments.AddRange(ageGroup.Children().Where(x => int.TryParse(x.Name, out _)));
                }

                foreach (var container in tournamentContainer.Children()
                    .Where(x => x.ContentType.Alias == "noneTitleEvents"))
                {
                    tournaments.AddRange(container.Children());
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error traversing content tree for tournaments");
            }

            return tournaments;
        }

        public async Task<IEnumerable<MigrationResult>> GetMigrationStatusAsync()
        {
            using var connection = new SqlConnection(_connectionString);
            var rows = await connection.QueryAsync(
                "SELECT TournamentKey, TournamentName, MigratedAt, GamesCount, RankingsCount, " +
                "StatisticsCount, PlacementsCount, Status, ErrorMessage " +
                "FROM EventDataMigrationLog ORDER BY MigratedAt DESC");

            return rows.Select(r => new MigrationResult
            {
                TournamentKey   = r.TournamentKey,
                TournamentName  = r.TournamentName ?? string.Empty,
                GamesCount      = r.GamesCount,
                RankingsCount   = r.RankingsCount,
                StatisticsCount = r.StatisticsCount,
                PlacementsCount = r.PlacementsCount,
                Success         = r.Status == "Success",
                ErrorMessage    = r.ErrorMessage
            });
        }

        private async Task LogMigrationAsync(MigrationResult result)
        {
            try
            {
                using var connection = new SqlConnection(_connectionString);
                await connection.ExecuteAsync("usp_LogMigration", new
                {
                    TournamentKey   = result.TournamentKey,
                    TournamentName  = result.TournamentName,
                    GamesCount      = result.GamesCount,
                    RankingsCount   = result.RankingsCount,
                    StatisticsCount = result.StatisticsCount,
                    PlacementsCount = result.PlacementsCount,
                    Status          = result.Success ? "Success" : "Failed",
                    ErrorMessage    = result.ErrorMessage
                }, commandType: CommandType.StoredProcedure);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to write migration log for {Key}", result.TournamentKey);
            }
        }
    }
}
