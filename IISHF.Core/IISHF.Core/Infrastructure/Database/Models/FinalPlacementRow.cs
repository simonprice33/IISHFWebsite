namespace IISHF.Core.Infrastructure.Database.Models
{
    public class FinalPlacementRow
    {
        public int PlacementId { get; set; }
        public Guid TournamentKey { get; set; }
        public string TournamentName { get; set; } = string.Empty;
        public string TeamName { get; set; } = string.Empty;
        public int FinalRanking { get; set; }
        public string? Iso3 { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
