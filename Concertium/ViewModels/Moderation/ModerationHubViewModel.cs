namespace Concertium.ViewModels.Moderation
{
    public class ModerationHubViewModel
    {
        public int PendingArtistsCount { get; set; }
        public int PendingVenuesCount { get; set; }
        public int PendingPerformancesCount { get; set; }
        public int PendingRecordingsCount { get; set; }
        public int TotalClaimsCount { get; set; }
        public int TotalReportsCount { get; set; }
        public bool IsAdmin { get; set; }

        public int TotalPendingCatalogAndMedia =>
            PendingArtistsCount + PendingVenuesCount + PendingPerformancesCount + PendingRecordingsCount;
    }
}