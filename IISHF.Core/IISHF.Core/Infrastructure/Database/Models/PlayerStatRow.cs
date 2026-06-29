namespace IISHF.Core.Infrastructure.Database.Models
{
    public class PlayerStatRow
    {
        public int StatId { get; set; }
        public Guid TournamentKey { get; set; }
        public string TournamentName { get; set; } = string.Empty;
        public string LicenseNumber { get; set; } = string.Empty;
        public string? PlayerName { get; set; }
        public string? TeamName { get; set; }
        public int Goals { get; set; }
        public int Assists { get; set; }
        public decimal Penalties { get; set; }
        public int GamesPlayed { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
