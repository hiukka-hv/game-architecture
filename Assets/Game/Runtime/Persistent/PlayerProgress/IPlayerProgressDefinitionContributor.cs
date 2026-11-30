namespace Game.Persistent
{
    /// <summary>Registers a feature's progress definitions and validation in the shared catalog.</summary>
    public interface IPlayerProgressDefinitionContributor
    {
        void RegisterDefinitions(GamePlayerProgressCatalog catalog);
    }
}
