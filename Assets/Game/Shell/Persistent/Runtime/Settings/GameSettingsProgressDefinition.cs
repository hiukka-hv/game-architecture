using System;
using Game.Settings;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Persistent
{
    [Serializable]
    internal sealed class GameSettingsProgressDefinition
    {
        internal static readonly PlayerProgressDataDefinition<GameSettingsProgressDefinition> Definition =
            new PlayerProgressDataDefinition<GameSettingsProgressDefinition>(
                "player.settings", 1, () => new GameSettingsProgressDefinition(), Validate, isRequired: false);

        public bool HasValue;
        public GameSettingsData Value;

        private static string Validate(GameSettingsProgressDefinition data)
        {
            if (!data.HasValue)
            {
                // Unity JsonUtility materializes nested objects even when the source value was null.
                return null;
            }
            if (data.Value == null)
            {
                return "Player settings are missing.";
            }
            try
            {
                GameSettingsData value = data.Value;
                if (GameSettingsValueValidator.NormalizeVolume(value.MasterVolume) != value.MasterVolume ||
                    GameSettingsValueValidator.NormalizeVolume(value.MusicVolume) != value.MusicVolume ||
                    GameSettingsValueValidator.NormalizeVolume(value.SoundVolume) != value.SoundVolume)
                {
                    return "Player settings contain an invalid volume.";
                }
                GameSettingsValueValidator.NormalizeLanguageCode(value.LanguageCode);
                GameSettingsValueValidator.NormalizeQualityPresetId(value.QualityPresetId);
                return null;
            }
            catch (ArgumentException exception)
            {
                return exception.Message;
            }
        }
    }
}
