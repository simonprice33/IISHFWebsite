namespace IISHF.Core.Models
{
    public class VideoFeedUpdate : TournamentBaseModel
    {
        public int FeedId { get; set; }

        public string FeedName { get; set; } = string.Empty;

        public Uri FeedUri { get; set; } = null!;

        public DateTime? LiveFeedDateTime { get; set; }
    }
}
