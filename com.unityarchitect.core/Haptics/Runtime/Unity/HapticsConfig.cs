using UnityEngine;
using UnityArchitect.Systems.Haptics;

namespace UnityArchitect.Platforms.Unity.Haptics
{
    /// <summary>ScriptableObject holding haptics settings; creates the runtime options.</summary>
    [CreateAssetMenu(fileName = "HapticsConfig", menuName = "Unity Architect/Haptics/Config")]
    public sealed class HapticsConfig : ScriptableObject
    {
        [SerializeField]
        private bool enabledByDefault = true;

        [Range(0f, HapticsOptions.MaximumIntervalSeconds)]
        [SerializeField]
        [Tooltip("Minimum time between accepted vibration requests. " + "Use zero only when the caller owns request coalescing.")]
        private float minimumIntervalSeconds = HapticsOptions.DefaultMinimumIntervalSeconds;

        public bool EnabledByDefault => enabledByDefault;
        public float MinimumIntervalSeconds => minimumIntervalSeconds;

        public HapticsOptions CreateOptions()
        {
            return new HapticsOptions(enabledByDefault, minimumIntervalSeconds);
        }

        public void Validate()
        {
            _ = CreateOptions();
        }
    }
}
