namespace UnityArchitect.Systems.Entitlements
{
    public sealed class EntitlementDefinition
    {
        public string Id { get; }

        public EntitlementDefinition(string id)
        {
            Id = EntitlementId.Require(id, nameof(id));
        }
    }
}
