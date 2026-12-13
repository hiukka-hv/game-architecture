namespace UnityArchitect.Platforms.Unity.Localization
{
    /// <summary>
    /// The font profile every localized text without its own profile uses. <see cref="Current"/> may be null until
    /// the application has loaded it; texts then keep their own font.
    /// </summary>
    public interface ILocalizedFontProfileSource
    {
        LocalizedFontProfile Current { get; }
    }
}
