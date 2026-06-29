using Dapper;
using IISHF.Core.Infrastructure.Database.Models;
using IISHF.Core.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Data;

namespace IISHF.Core.Services.Data
{
    /// <summary>
    /// Writes all tournament operational data to custom SQL tables using Dapper.
    /// Always dual-writes alongside Umbraco — Umbraco retains images, documents,
    /// member accounts and workflow. SQL holds all queryable tournament data.
    /// TournamentKey (Umbraco GUID) is the partition key throughout.
    /// </summary>
    public class SqlTournamentDataService
    {
        private readonly string _connectionString;
        private readonly ILogger<SqlTournamentDataService> _logger;

        public SqlTournamentDataService(IConfiguration configuration, ILogger<SqlTournamentDataService> logger)
        {
            _connectionString = configuration.GetConnectionString("umbracoDbDSN")
                ?? throw new InvalidOperationException("umbracoDbDSN connection string is not configured");
            _logger = logger;
        }

        private SqlConnection CreateConnection() => new SqlConnection(_connectionString);

        // ── Tournament Events ─────────────────────────────────────────────────

        public async Task UpsertTournamentEventAsync(TournamentEventRow row)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_UpsertTournamentEvent", new
            {
                row.TournamentKey,
                row.TournamentName,
                row.SanctionNumber,
                row.EventYear,
                row.Category,
                row.AgeGroup,
                row.TitleEvent,
                row.IsChampionships,
                row.EventStartDate,
                row.EventEndDate,
                row.HostClub,
                row.HostContact,
                row.HostPhoneNumber,
                row.HostEmail,
                row.HostWebsite,
                row.VenueName,
                row.VenueAddress,
                row.RinkLength,
                row.RinkWidth,
                row.RinkFloor
            }, commandType: CommandType.StoredProcedure);

            _logger.LogInformation("Upserted tournament event {Name} ({Key})", row.TournamentName, row.TournamentKey);
        }

        public async Task<TournamentEventRow?> GetTournamentEventAsync(Guid tournamentKey)
        {
            using var connection = CreateConnection();
            return await connection.QuerySingleOrDefaultAsync<TournamentEventRow>(
                "usp_GetTournamentEvent",
                new { TournamentKey = tournamentKey },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<IEnumerable<TournamentEventRow>> GetTournamentsByYearAsync(int year)
        {
            using var connection = CreateConnection();
            return await connection.QueryAsync<TournamentEventRow>(
                "usp_GetTournamentsByYear",
                new { EventYear = year },
                commandType: CommandType.StoredProcedure);
        }

        // ── Tournament Teams ──────────────────────────────────────────────────

        public async Task UpsertTournamentTeamAsync(TournamentTeamRow row)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_UpsertTournamentTeam", new
            {
                row.TournamentKey,
                row.TournamentName,
                row.TeamKey,
                row.TeamName,
                row.NmaTeamKey,
                row.NmaTeamId,
                row.NmaKey,
                row.NmaName,
                row.NmaEmail,
                row.CountryIso3,
                row.Group,
                row.JerseyOneColour,
                row.JerseyTwoColour,
                row.TeamSignatory,
                row.IssuingCountry,
                row.TeamContactName,
                row.TeamContactEmail
            }, commandType: CommandType.StoredProcedure);
        }

        public async Task UpdateTeamItcStatusAsync(Guid tournamentKey, Guid teamKey, bool submitted, DateTime? submissionDate, string? submittedBy)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_UpdateTeamItcStatus", new
            {
                TournamentKey    = tournamentKey,
                TeamKey          = teamKey,
                ItcSubmitted     = submitted,
                ItcSubmissionDate = submissionDate,
                ItcSubmittedBy   = submittedBy
            }, commandType: CommandType.StoredProcedure);
        }

        public async Task UpdateTeamNmaApprovalAsync(Guid tournamentKey, Guid teamKey, DateTime? approvedDate, string? approver)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_UpdateTeamNmaApproval", new
            {
                TournamentKey = tournamentKey,
                TeamKey       = teamKey,
                ApprovedDate  = approvedDate,
                Approver      = approver
            }, commandType: CommandType.StoredProcedure);
        }

        public async Task UpdateTeamIishfApprovalAsync(Guid tournamentKey, Guid teamKey, DateTime? approvedDate, string? approver)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_UpdateTeamIishfApproval", new
            {
                TournamentKey = tournamentKey,
                TeamKey       = teamKey,
                ApprovedDate  = approvedDate,
                Approver      = approver,
                ItcApproved   = true
            }, commandType: CommandType.StoredProcedure);
        }

        public async Task UpdateTeamItcRejectionAsync(Guid tournamentKey, Guid teamKey, string? rejectionReason)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_UpdateTeamItcRejection", new
            {
                TournamentKey   = tournamentKey,
                TeamKey         = teamKey,
                RejectionReason = rejectionReason
            }, commandType: CommandType.StoredProcedure);
        }

        public async Task UpdateTeamSubmissionStatusAsync(Guid tournamentKey, Guid teamKey, bool submitted, DateTime? submissionDate, string? submittedBy)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_UpdateTeamSubmissionStatus", new
            {
                TournamentKey     = tournamentKey,
                TeamKey           = teamKey,
                TeamInfoSubmitted = submitted,
                SubmissionDate    = submissionDate,
                SubmittedBy       = submittedBy
            }, commandType: CommandType.StoredProcedure);
        }

        public async Task UpdateLastReminderSentAsync(Guid tournamentKey, Guid teamKey, DateTime reminderDate)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_UpdateTeamLastReminderSent", new
            {
                TournamentKey = tournamentKey,
                TeamKey       = teamKey,
                ReminderDate  = reminderDate
            }, commandType: CommandType.StoredProcedure);
        }

        public async Task ResetTeamSubmissionStatusAsync(Guid tournamentKey, Guid teamKey)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_ResetTeamSubmissionStatus", new
            {
                TournamentKey = tournamentKey,
                TeamKey       = teamKey
            }, commandType: CommandType.StoredProcedure);
        }

        public async Task ResetTeamItcStatusAsync(Guid tournamentKey, Guid teamKey)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_ResetTeamItcStatus", new
            {
                TournamentKey = tournamentKey,
                TeamKey       = teamKey
            }, commandType: CommandType.StoredProcedure);
        }

        public async Task<IEnumerable<TournamentTeamRow>> GetTournamentTeamsAsync(Guid tournamentKey)
        {
            using var connection = CreateConnection();
            return await connection.QueryAsync<TournamentTeamRow>(
                "usp_GetTournamentTeams",
                new { TournamentKey = tournamentKey },
                commandType: CommandType.StoredProcedure);
        }

        public async Task DeleteTournamentTeamAsync(Guid tournamentKey, Guid teamKey)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_DeleteTournamentTeam", new
            {
                TournamentKey = tournamentKey,
                TeamKey       = teamKey
            }, commandType: CommandType.StoredProcedure);
        }

        // ── Roster Members ────────────────────────────────────────────────────

        public async Task UpsertRosterMemberAsync(RosterMemberRow row)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_UpsertRosterMember", new
            {
                row.TournamentKey,
                row.TournamentName,
                row.TeamKey,
                row.TeamName,
                row.RosterMemberKey,
                row.LicenseNumber,
                row.FirstName,
                row.LastName,
                row.PlayerName,
                DateOfBirth     = row.DateOfBirth.HasValue ? row.DateOfBirth.Value.Date : (DateTime?)null,
                row.Gender,
                row.Nationality,
                row.Iso3,
                row.Role,
                row.JerseyNumber,
                row.IsBenchOfficial,
                row.IsGuest,
                row.NmaCheck,
                row.IishfCheck,
                row.Comments
            }, commandType: CommandType.StoredProcedure);
        }

        public async Task UpsertRosterMembersAsync(Guid tournamentKey, string tournamentName, Guid teamKey, string teamName, IEnumerable<RosterMemberRow> members)
        {
            using var connection = CreateConnection();
            await connection.OpenAsync();

            foreach (var row in members)
            {
                row.TournamentKey  = tournamentKey;
                row.TournamentName = tournamentName;
                row.TeamKey        = teamKey;
                row.TeamName       = teamName;
                await connection.ExecuteAsync("usp_UpsertRosterMember", new
                {
                    row.TournamentKey,
                    row.TournamentName,
                    row.TeamKey,
                    row.TeamName,
                    row.RosterMemberKey,
                    row.LicenseNumber,
                    row.FirstName,
                    row.LastName,
                    row.PlayerName,
                    DateOfBirth     = row.DateOfBirth.HasValue ? row.DateOfBirth.Value.Date : (DateTime?)null,
                    row.Gender,
                    row.Nationality,
                    row.Iso3,
                    row.Role,
                    row.JerseyNumber,
                    row.IsBenchOfficial,
                    row.IsGuest,
                    row.NmaCheck,
                    row.IishfCheck,
                    row.Comments
                }, commandType: CommandType.StoredProcedure);
            }

            _logger.LogInformation("Upserted {Count} roster members for team {TeamKey}", members.Count(), teamKey);
        }

        public async Task UpdateRosterNmaChecksAsync(Guid tournamentKey, Guid teamKey, string licenseNumber, bool nmaCheck, bool iishfCheck, string? comments)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_UpdateRosterNmaChecks", new
            {
                TournamentKey = tournamentKey,
                TeamKey       = teamKey,
                LicenseNumber = licenseNumber,
                NmaCheck      = nmaCheck,
                IishfCheck    = iishfCheck,
                Comments      = comments
            }, commandType: CommandType.StoredProcedure);
        }

        public async Task<IEnumerable<RosterMemberRow>> GetRosterMembersAsync(Guid tournamentKey, Guid teamKey)
        {
            using var connection = CreateConnection();
            return await connection.QueryAsync<RosterMemberRow>(
                "usp_GetRosterMembers",
                new { TournamentKey = tournamentKey, TeamKey = teamKey },
                commandType: CommandType.StoredProcedure);
        }

        public async Task DeleteRosterMemberAsync(Guid rosterMemberKey)
        {
            using var connection = CreateConnection();
            await connection.ExecuteAsync("usp_DeleteRosterMember",
                new { RosterMemberKey = rosterMemberKey },
                commandType: CommandType.StoredProcedure);
        }

        // ── Dashboard ─────────────────────────────────────────────────────────

        public async Task<IEnumerable<CurrentYearSubmissionRow>> GetCurrentYearSubmissionStatusAsync(int year)
        {
            using var connection = CreateConnection();
            return await connection.QueryAsync<CurrentYearSubmissionRow>(
                "usp_GetCurrentYearSubmissionStatus",
                new { EventYear = year },
                commandType: CommandType.StoredProcedure);
        }
    }
}
