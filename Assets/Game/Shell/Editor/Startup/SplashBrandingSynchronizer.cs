using System;
using Game.Splash;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Bakes the Player Settings icon reference before Play/build. Runtime never queries Editor APIs.
    /// </summary>
    [InitializeOnLoad]
    public sealed class SplashBrandingSynchronizer : IPreprocessBuildWithReport
    {
        static SplashBrandingSynchronizer()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        public int callbackOrder => -1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            SynchronizeConfigs(report.summary.platform);
        }

        internal static Texture2D ResolveIcon(BuildTarget target)
        {
            NamedBuildTarget namedTarget = NamedBuildTarget.FromBuildTargetGroup(
                BuildPipeline.GetBuildTargetGroup(target));
            Texture2D selected = null;
            PlatformIconKind[] kinds = PlayerSettings.GetSupportedIconKinds(namedTarget);
            if (kinds != null)
            {
                foreach (PlatformIconKind kind in kinds)
                {
                    PlatformIcon[] slots = PlayerSettings.GetPlatformIcons(namedTarget, kind);
                    foreach (PlatformIcon slot in slots)
                    {
                        // An adaptive/layered icon is not a complete flat image.
                        if (slot.maxLayerCount == 1 && slot.layerCount > 0)
                        {
                            selected = SelectLarger(selected, slot.GetTexture(0));
                        }
                    }
                }
            }

            if (selected == null)
            {
                selected = SelectLargest(PlayerSettings.GetIcons(namedTarget, IconKind.Application));
            }

            return selected != null
                ? selected
                : SelectLargest(PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any));
        }

        internal static Texture2D SelectLargest(Texture2D[] textures)
        {
            Texture2D selected = null;
            if (textures != null)
            {
                foreach (Texture2D texture in textures)
                {
                    selected = SelectLarger(selected, texture);
                }
            }

            return selected;
        }

        internal static bool ApplyIcon(SplashConfig config, Texture2D icon)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            using (SerializedObject serialized = new SerializedObject(config))
            {
                SerializedProperty iconProperty = serialized.FindProperty("applicationIcon");
                if (iconProperty.objectReferenceValue == icon)
                {
                    return false;
                }

                iconProperty.objectReferenceValue = icon;
                // This is a derived cache, not an independently authored setting.
                return serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static Texture2D SelectLarger(Texture2D selected, Texture2D candidate)
        {
            if (candidate == null)
            {
                return selected;
            }

            return selected == null ||
                   (long)candidate.width * candidate.height > (long)selected.width * selected.height
                ? candidate
                : selected;
        }

        private static void SynchronizeConfigs(BuildTarget target)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Game"))
            {
                return;
            }

            Texture2D icon = ResolveIcon(target);
            string[] guids = AssetDatabase.FindAssets("t:SplashConfig", new[] { "Assets/Game" });
            foreach (string guid in guids)
            {
                SplashConfig config = AssetDatabase.LoadAssetAtPath<SplashConfig>(
                    AssetDatabase.GUIDToAssetPath(guid));
                if (ApplyIcon(config, icon))
                {
                    AssetDatabase.SaveAssetIfDirty(config);
                }
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode)
            {
                return;
            }

            try
            {
                SynchronizeConfigs(EditorUserBuildSettings.activeBuildTarget);
            }
            catch (Exception exception)
            {
                EditorApplication.isPlaying = false;
                Debug.LogException(exception);
            }
        }
    }
}
