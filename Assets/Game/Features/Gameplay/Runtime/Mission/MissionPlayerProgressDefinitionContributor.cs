using Game.Persistent;

namespace Game.Gameplay
{
    internal sealed class MissionPlayerProgressDefinitionContributor : IPlayerProgressDefinitionContributor
    {
        public void RegisterDefinitions(GamePlayerProgressCatalog catalog)
        {
            MissionProgressDefinitions.Register(catalog);
        }
    }
}
