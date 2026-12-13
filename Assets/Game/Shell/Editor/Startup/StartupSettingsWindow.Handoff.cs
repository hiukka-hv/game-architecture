using System;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    public sealed partial class StartupSettingsWindow
    {
        private const string OverlayColorProperty = "overlayColor";

        private void ApplyVisualHandoff()
        {
            if (!SettingsEditorUtility.CanEdit || transitionConfig == null)
            {
                return;
            }

            try
            {
                RequireEditable(transitionConfig, "Transition Config");
                Undo.RecordObject(transitionConfig, "Apply Seamless Startup Background");
                using (var serialized = new SerializedObject(transitionConfig))
                {
                    serialized.FindProperty(OverlayColorProperty).colorValue = _startupBackgroundColor;
                    serialized.ApplyModifiedProperties();
                }

                EditorUtility.SetDirty(transitionConfig);
                PlayerSettings.SplashScreen.backgroundColor = _startupBackgroundColor;
                AssetDatabase.SaveAssets();
                _status = "Unity Splash and the transition overlay now use the same startup background color.";
                _statusType = MessageType.Info;
            }
            catch (Exception exception)
            {
                _status = exception.Message;
                _statusType = MessageType.Error;
            }
        }

        private static void RequireEditable(UnityEngine.Object config, string label)
        {
            if (GameConfigsInUse.IsReadOnly(config))
            {
                throw new InvalidOperationException(
                    $"{label} comes from a read-only package. Create the game's copy first.");
            }
        }

        private static bool ColorsApproximatelyEqual(
            Color left,
            Color right)
        {
            return Mathf.Approximately(left.r, right.r) &&
                   Mathf.Approximately(left.g, right.g) &&
                   Mathf.Approximately(left.b, right.b) &&
                   Mathf.Approximately(left.a, right.a);
        }
    }
}
