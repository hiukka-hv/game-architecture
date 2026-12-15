namespace Game.Tracking
{
    /// <summary>The groups of tracking placements a <see cref="TrackingConfig"/> lists.</summary>
    public enum TrackingPlacementKind
    {
        /// <summary>Where a shop or pack offer opens: <c>iap_show</c>, <c>iap_click</c>, <c>iap_purchase</c>.</summary>
        Iap = 0,

        /// <summary>Where an ad shows; an ad placement id may be used as is.</summary>
        Ad = 1,

        /// <summary>Where a resource is earned: <c>resource_earn</c>.</summary>
        ResourceEarn = 2,

        /// <summary>Where a resource is spent: <c>spend_resource</c>.</summary>
        ResourceSpend = 3,

        /// <summary>Where a loading happens: <c>loading_start</c>, <c>loading_finish</c>.</summary>
        Loading = 4,

        /// <summary>Where a feature opens or first shows: <c>feature_open</c>, <c>feature_first_show</c>.</summary>
        Feature = 5,
    }
}
