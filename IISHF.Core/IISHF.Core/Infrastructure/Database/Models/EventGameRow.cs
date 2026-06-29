namespace IISHF.Core.Infrastructure.Database.Models
{
    public class EventGameRow
    {
        public int GameId { get; set; }
        public Guid TournamentKey { get; set; }
        public string TournamentName { get; set; } = string.Empty;
        public int GameNumber { get; set; }
        public string? HomeTeam { get; set; }
        public string? AwayTeam { get; set; }
        public int? HomeScore { get; set; }
        public int? AwayScore { get; set; }
        public DateTime? ScheduledAt { get; set; }
        public string? GroupName { get; set; }
        public string? Remarks { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
