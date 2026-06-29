namespace IISHF.Core.Infrastructure.Database.Models
{
    public class GroupRankingRow
    {
        public int RankingId { get; set; }
        public Guid TournamentKey { get; set; }
        public string TournamentName { get; set; } = string.Empty;
        public string TeamName { get; set; } = string.Empty;
        public string? GroupName { get; set; }
        public int Games { get; set; }
        public int Won { get; set; }
        public int Lost { get; set; }
        public int Tied { get; set; }
        public int GoalsFor { get; set; }
        public int GoalsAgainst { get; set; }
        public int Difference { get; set; }
        public int Points { get; set; }
        public decimal? TiedWeight { get; set; }
        public int? GroupPlacement { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
