namespace IISHF.Core.Infrastructure.Database.Models
{
    public class RosterMemberRow
    {
        public int RosterRowId { get; set; }
        public Guid TournamentKey { get; set; }
        public string TournamentName { get; set; } = string.Empty;
        public Guid TeamKey { get; set; }
        public string TeamName { get; set; } = string.Empty;
        public Guid RosterMemberKey { get; set; }
        public string? LicenseNumber { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? PlayerName { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public string? Gender { get; set; }
        public string? Nationality { get; set; }
        public string? Iso3 { get; set; }
        public string? Role { get; set; }
        public int? JerseyNumber { get; set; }
        public bool IsBenchOfficial { get; set; }
        public bool IsGuest { get; set; }
        public bool NmaCheck { get; set; }
        public bool IishfCheck { get; set; }
        public string? Comments { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
