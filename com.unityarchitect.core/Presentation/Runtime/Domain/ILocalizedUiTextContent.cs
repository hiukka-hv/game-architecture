namespace UnityArchitect.Systems.Presentation
{
    /// <summary>
    /// Text content that is driven by a localization key instead of a literal string.
    /// </summary>
    public interface ILocalizedUiTextContent : IUiTextContent
    {
        string LocalizationKey { get; }

        int ArgumentCount { get; }

        void SetLocalizationKey(string key);

        void SetArguments(params object[] arguments);

        void ClearArguments();
    }
}
