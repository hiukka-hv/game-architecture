using System;
using Game.ApplicationRouting;
using Game.Bootstrap;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Scene;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.Samples
{
    /// <summary>
    /// The shell routing plus one play route, added the way a game template adds its own, so shell tests
    /// can navigate without any template. The unsaved assets live until the domain reloads.
    /// </summary>
    internal static class SampleRouting
    {
        internal const string RouteId = "sample";
        private const string ConfigPath = "Assets/Game/Configs/Flow/ApplicationRoutingConfig.asset";

        private static ApplicationRoutingConfig _config;

        internal static ApplicationRoutingConfig Load()
        {
            if (_config == null)
            {
                _config = Create();
            }

            return _config;
        }

        internal static ApplicationRoute Route => Load().PlayRoute;

        private static ApplicationRoutingConfig Create()
        {
            ApplicationRoutingConfig shell = AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(ConfigPath);
            Assert.That(shell, Is.Not.Null);

            GameScene scene = CreateUnsaved<GameScene>("SampleScene");
            Write(scene, serialized =>
            {
                serialized.FindProperty("id").stringValue = RouteId;
                serialized.FindProperty("address").stringValue = "scenes/" + RouteId;
            });
            ApplicationRoute route = CreateUnsaved<ApplicationRoute>("SampleRoute");
            Write(route, serialized =>
            {
                serialized.FindProperty("id").stringValue = RouteId;
                serialized.FindProperty("scene").objectReferenceValue = scene;
                serialized.FindProperty("loadingMessageKey").stringValue = "ui.loading.enter_menu";
            });
            GameFeatureSet featureSet = CreateUnsaved<GameFeatureSet>("SampleFeatureSet");
            Write(featureSet, serialized =>
            {
                SerializedProperty routes = serialized.FindProperty("routes");
                routes.arraySize = 1;
                routes.GetArrayElementAtIndex(0).objectReferenceValue = route;
                serialized.FindProperty("playRoute").objectReferenceValue = route;
                SerializedProperty overrides = serialized.FindProperty("routeOverrides");
                overrides.arraySize = 1;
                SerializedProperty entry = overrides.GetArrayElementAtIndex(0);
                entry.FindPropertyRelative("fromRoute").objectReferenceValue = route;
                entry.FindPropertyRelative("toRoute").objectReferenceValue = shell.InitialRoute;
            });

            GameFeatureContent content = GameFeatureContent.Combine(new[] { featureSet });
            ApplicationRoutingConfig extended =
                shell.CreateExtended(content.Routes, content.RouteOverrides, content.PlayRoute);
            extended.Validate();
            return extended;
        }

        private static T CreateUnsaved<T>(string name) where T : ScriptableObject
        {
            T created = ScriptableObject.CreateInstance<T>();
            created.name = name;
            created.hideFlags = HideFlags.HideAndDontSave;
            return created;
        }

        private static void Write(UnityEngine.Object target, Action<SerializedObject> change)
        {
            using (var serialized = new SerializedObject(target))
            {
                change(serialized);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
