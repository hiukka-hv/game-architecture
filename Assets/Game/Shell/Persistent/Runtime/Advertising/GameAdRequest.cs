namespace Game.Persistent
{
    /// <summary>The game asked to show an ad: which placement, its format and whether an ad was already loaded.</summary>
    public readonly struct GameAdRequest
    {
        public GameAdRequest(string placementId, string formatKey, bool isLoaded)
        {
            PlacementId = placementId;
            FormatKey = formatKey;
            IsLoaded = isLoaded;
        }

        public string PlacementId { get; }
        public string FormatKey { get; }
        public bool IsLoaded { get; }
    }
}
