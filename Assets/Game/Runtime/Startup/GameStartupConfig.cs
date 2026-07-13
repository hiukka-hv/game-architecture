using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Startup
{
    [CreateAssetMenu(
        fileName = "GameStartupConfig",
        menuName = "Unity Architect/Game Flow/Game Startup Config")]
    public sealed class GameStartupConfig : ScriptableObject
    {
        [Header("Save")]
        [SerializeField]
        private string settingsSaveKey;

        [Header("Order")]
        [SerializeField]
        private int loadSettingsOrder;

        [SerializeField]
        [FormerlySerializedAs("loadPersistentSceneOrder")]
        private int loadStartupScenesOrder;

        public string SettingsSaveKey =>
            settingsSaveKey;

        public int LoadSettingsOrder =>
            loadSettingsOrder;

        public int LoadStartupScenesOrder =>
            loadStartupScenesOrder;

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(
                    settingsSaveKey))
            {
                throw new InvalidOperationException(
                    "Settings save key is not configured.");
            }
        }
    }
}
