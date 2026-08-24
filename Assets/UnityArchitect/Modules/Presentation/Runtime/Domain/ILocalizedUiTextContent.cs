namespace UnityArchitect.Systems.Presentation
{
    public interface ILocalizedUiTextContent : IUiTextContent
    {
        string LocalizationKey { get; }

        int ArgumentCount { get; }

        void SetLocalizationKey(string key);

        void SetArguments(params object[] arguments);

        void ClearArguments();
    }
}
