using IISHF.Core.Services.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Web.Common.Filters;

namespace IISHF.Core.Controllers.ApiControllers
{
    /// <summary>
    /// Admin-only endpoints for migrating event data from Umbraco content
    /// to custom SQL tables. Requires Umbraco back-office login.
    ///
    /// Run order:
    ///   1. POST /api/migration/status          — check what's already migrated
    ///   2. POST /api/migration/tournament/{id} — migrate a single tournament (test first)
    ///   3. POST /api/migration/all             — migrate everything
    ///   4. Verify data in SQL tables
    ///   5. Flip EventDataStore:UseCustomTables to true in appsettings.json
    ///   6. Restart the service
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class MigrationController : ControllerBase
    {
        private readonly IEventDataMigrationService _migrationService;
        private readonly ILogger<MigrationController> _logger;

        public MigrationController(
            IEventDataMigrationService migrationService,
            ILogger<MigrationController> logger)
        {
            _migrationService = migrationService;
            _logger = logger;
        }

        /// <summary>
        /// Returns migration status for all previously migrated tournaments.
        /// </summary>
        [HttpGet("status")]
        public async Task<IActionResult> GetStatus()
        {
            var results = await _migrationService.GetMigrationStatusAsync();
            return Ok(results);
        }

        /// <summary>
        /// Migrates a single tournament by its Umbraco content GUID (Key).
        /// Use this to test migration on one tournament before running all.
        /// The GUID is the IPublishedContent.Key value visible in the Umbraco backoffice.
        /// </summary>
        [HttpPost("tournament/{tournamentKey:guid}")]
        public async Task<IActionResult> MigrateTournament(Guid tournamentKey, CancellationToken cancellationToken)
        {
            _logger.LogInformation("Manual migration requested for tournament {TournamentKey}", tournamentKey);

            var result = await _migrationService.MigrateTournamentAsync(tournamentKey, cancellationToken);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        /// <summary>
        /// Migrates ALL tournaments from Umbraco to custom tables.
        /// Safe to run multiple times — all writes are upserts.
        /// This can take several minutes depending on data volume.
        /// </summary>
        [HttpPost("all")]
        public async Task<IActionResult> MigrateAll(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Full migration requested by admin");

            var summary = await _migrationService.MigrateAllTournamentsAsync(cancellationToken);

            return Ok(summary);
        }
    }
}
