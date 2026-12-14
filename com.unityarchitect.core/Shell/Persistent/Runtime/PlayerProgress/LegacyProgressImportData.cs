using System;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Persistent
{
    [Serializable]
    public sealed class LegacyProgressImportData
    {
        public static readonly PlayerProgressDataDefinition<LegacyProgressImportData> Definition =
            new PlayerProgressDataDefinition<LegacyProgressImportData>(
                "migration.legacy_mission", 1, () => new LegacyProgressImportData(), data => null);

        public bool Imported;
    }
}
