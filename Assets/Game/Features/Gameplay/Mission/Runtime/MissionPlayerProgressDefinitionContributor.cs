using Game.Persistent;
using Game.Gameplay;

namespace Game.Mission
{
    internal sealed class MissionPlayerProgressDefinitionContributor : IPlayerProgressDefinitionContributor
    {
        public void RegisterDefinitions(GamePlayerProgressCatalog catalog)
        {
            MissionProgressDefinitions.Register(catalog);
        }
    }
}
