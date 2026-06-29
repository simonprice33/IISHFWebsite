namespace IISHF.Core.Infrastructure.Database.Models
{
    /// <summary>
    /// Result row from usp_GetCurrentYearSubmissionStatus.
    /// Replaces the N+1 query pattern in CurrentYearTeamInformationSubmissionStatus.
    /// </summary>
    public class CurrentYearSubmissionRow
    {
        public Guid TournamentKey { get; set; }
        public string TournamentName { get; set; } = string.Empty;
        public string? SanctionNumber { get; set; }
        public DateTime? EventStartDate { get; set; }
        public DateTime? EventEndDate { get; set; }
        public DateTime? DueDate { get; set; }
        public string? Category { get; set; }
        public Guid TeamKey { get; set; }
        public string TeamName { get; set; } = string.Empty;
        public string? NmaName { get; set; }
        public string? NmaEmail { get; set; }
        public string? TeamContactName { get; set; }
        public string? TeamContactEmail { get; set; }
        public bool TeamInfoSubmitted { get; set; }
        public DateTime? TeamInfoSubmissionDate { get; set; }
        public DateTime? LastReminderSent { get; set; }
        public bool ItcSubmitted { get; set; }
        public DateTime? ItcSubmissionDate { get; set; }
        public bool ItcApproved { get; set; }
        public DateTime? NmaApprovedDate { get; set; }
        public DateTime? IishfApprovedDate { get; set; }
    }
}
