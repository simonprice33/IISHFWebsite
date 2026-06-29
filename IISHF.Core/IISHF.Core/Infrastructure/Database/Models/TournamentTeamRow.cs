namespace IISHF.Core.Infrastructure.Database.Models
{
    public class TournamentTeamRow
    {
        public int TeamRowId { get; set; }
        public Guid TournamentKey { get; set; }
        public string TournamentName { get; set; } = string.Empty;
        public Guid TeamKey { get; set; }
        public string TeamName { get; set; } = string.Empty;
        public Guid? NmaTeamKey { get; set; }
        public int? NmaTeamId { get; set; }
        public Guid? NmaKey { get; set; }
        public string? NmaName { get; set; }
        public string? NmaEmail { get; set; }
        public string? CountryIso3 { get; set; }
        public string? Group { get; set; }
        public string? JerseyOneColour { get; set; }
        public string? JerseyTwoColour { get; set; }
        public string? TeamSignatory { get; set; }
        public string? IssuingCountry { get; set; }
        public string? TeamContactName { get; set; }
        public string? TeamContactEmail { get; set; }
        // ITC status
        public bool ItcSubmitted { get; set; }
        public DateTime? ItcSubmissionDate { get; set; }
        public string? ItcSubmittedBy { get; set; }
        public DateTime? NmaApprovedDate { get; set; }
        public string? NmaApprover { get; set; }
        public DateTime? IishfApprovedDate { get; set; }
        public string? IishfApprover { get; set; }
        public bool ItcApproved { get; set; }
        public string? ItcRejectionReason { get; set; }
        // Team information submission
        public bool TeamInfoSubmitted { get; set; }
        public DateTime? TeamInfoSubmissionDate { get; set; }
        public string? TeamInfoSubmittedBy { get; set; }
        public DateTime? LastReminderSent { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
