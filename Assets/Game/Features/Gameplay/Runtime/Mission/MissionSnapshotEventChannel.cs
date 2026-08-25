using UnityEngine;
using UnityArchitect.Platforms.Unity.Events;

namespace Game.Gameplay
{
    [CreateAssetMenu(
        fileName = "MissionSnapshotEventChannel",
        menuName = "Unity Architect/Gameplay/Mission Snapshot Channel")]
    public sealed class MissionSnapshotEventChannel :
        ScriptableEventChannel<MissionSnapshot>
    {
    }
}
