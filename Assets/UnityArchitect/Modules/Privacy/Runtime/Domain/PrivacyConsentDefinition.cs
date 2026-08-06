namespace UnityArchitect.Systems.Privacy
{
    public sealed class PrivacyConsentDefinition
    {
        public string Id { get; }

        public PrivacyConsentDefinition(string id)
        {
            Id = PrivacyPurposeId.Require(id, nameof(id));
        }
    }
}
