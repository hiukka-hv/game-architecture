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

        /// <summary>
        /// A template's example (a sample mode with its popups and text): it runs in the template's own repository and
        /// is left out wherever a game's feature set is loaded, so a game runs only what it copied.
        /// </summary>
        Example = 2,
    }
}
