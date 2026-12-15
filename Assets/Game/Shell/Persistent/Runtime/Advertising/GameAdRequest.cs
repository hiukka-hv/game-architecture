namespace Game.Persistent
{
    /// <summary>
    /// The game asked to show an ad: which placement, its format, whether an ad was already loaded, and the tracking
    /// placement the game gave it (empty when none).
    /// </summary>
    public readonly struct GameAdRequest
    {
        public GameAdRequest(string placementId, string formatKey, bool isLoaded, string trackingPlacement = null)
        {
            TrackingPlacement = trackingPlacement ?? string.Empty;
            PlacementId = placementId;
            FormatKey = formatKey;
            IsLoaded = isLoaded;
        }

        public string PlacementId { get; }
        public string FormatKey { get; }
        public bool IsLoaded { get; }
        public string TrackingPlacement { get; }
    }
}
