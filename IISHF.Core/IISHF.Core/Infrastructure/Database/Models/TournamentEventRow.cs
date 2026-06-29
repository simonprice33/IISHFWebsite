namespace IISHF.Core.Infrastructure.Database.Models
{
    public class TournamentEventRow
    {
        public int EventRowId { get; set; }
        public Guid TournamentKey { get; set; }
        public string TournamentName { get; set; } = string.Empty;
        public string? SanctionNumber { get; set; }
        public int EventYear { get; set; }
        public string? Category { get; set; }
        public string? AgeGroup { get; set; }
        public string? TitleEvent { get; set; }
        public bool IsChampionships { get; set; }
        public DateTime? EventStartDate { get; set; }
        public DateTime? EventEndDate { get; set; }
        public DateTime? DueDate { get; set; }
        public string? HostClub { get; set; }
        public string? HostContact { get; set; }
        public string? HostPhoneNumber { get; set; }
        public string? HostEmail { get; set; }
        public string? HostWebsite { get; set; }
        public string? VenueName { get; set; }
        public string? VenueAddress { get; set; }
        public decimal? RinkLength { get; set; }
        public decimal? RinkWidth { get; set; }
        public string? RinkFloor { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
