using UnityEngine;
using UnityArchitect.Platforms.Unity.Events;
using Game.Gameplay;

namespace Game.Mission
{
    [CreateAssetMenu(
        fileName = "MissionSnapshotEventChannel",
        menuName = "Unity Architect/Gameplay/Mission Snapshot Channel")]
    public sealed class MissionSnapshotEventChannel :
        ScriptableEventChannel<MissionSnapshot>
    {
    }
}
