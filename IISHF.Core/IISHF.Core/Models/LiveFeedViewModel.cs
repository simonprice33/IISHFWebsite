namespace IISHF.Core.Models
{
    public class LiveFeedViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? FeedUrl { get; set; }
        public DateTime LiveFeedDateTime { get; set; }
        public int FeedOrder { get; set; }
        public bool ShowInSite { get; set; }
    }
}
