namespace Game.Bootstrap
{
    /// <summary>
    /// Who owns a feature set. When a template's and a game's feature sets supply a config of the same type, the
    /// game's wins; two of one layer is still an error.
    /// </summary>
    public enum GameFeatureLayer
    {
        /// <summary>A game's own feature set, in <c>Assets/Game/&lt;Game&gt;</c>.</summary>
        Game = 0,

        /// <summary>A template's feature set, which a game built on it may override.</summary>
        Template = 1,
    }
}
