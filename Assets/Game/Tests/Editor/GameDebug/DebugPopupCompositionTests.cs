using System.Linq;
using Game.GameDebug;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.GameDebug
{
    public sealed class DebugPopupCompositionTests
    {
        private const string PopupPath = "Assets/Game/Presentation/Prefabs/Popups/Debug/DebugPopup.prefab";
        private const string MenuScreenPath = "Assets/Game/Presentation/Prefabs/Screens/Menu/MenuScreen.prefab";
        private const string CatalogPath = "Assets/Game/Configs/Presentation/MenuUINavigationCatalog.asset";

        [Test]
        public void Popup_WhenImported_WiresViewPresenterAndInactiveRowTemplates()
        {
            var popup = AssetDatabase.LoadAssetAtPath<GameObject>(PopupPath);
            Assert.That(popup, Is.Not.Null, $"Missing '{PopupPath}'.");
            GameDebugView view = popup.GetComponentInChildren<GameDebugView>(true);
            Assert.That(view, Is.Not.Null);
            Assert.DoesNotThrow(view.ValidateConfiguration);
            var binder = popup.GetComponentInChildren<GameDebugPresenterBinder>(true);
            Assert.That(new SerializedObject(binder).FindProperty("view").objectReferenceValue, Is.SameAs(view));

            var serialized = new SerializedObject(view);
            foreach (string row in new[] { "titleRow", "valueRow", "buttonRow", "toggleRow", "textFieldRow" })
            {
                var template = (GameObject)serialized.FindProperty(row).objectReferenceValue;
                Assert.That(template.activeSelf, Is.False, $"{row} is a template and stays inactive.");
            }

            Assert.That(popup.GetComponentsInChildren<MonoBehaviour>(true)
                .Any(behaviour => behaviour == null), Is.False, "no missing scripts");
        }

        [Test]
        public void MenuCatalog_RoutesDebugToThePopup()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ScriptableObject>(CatalogPath);
            SerializedProperty entries = new SerializedObject(catalog).FindProperty("entries");
            string guid = AssetDatabase.AssetPathToGUID(PopupPath);
            bool found = Enumerable.Range(0, entries.arraySize).Select(entries.GetArrayElementAtIndex).Any(entry =>
                entry.FindPropertyRelative("route").stringValue == GameDebugLauncherBinder.DefaultRoute
                && entry.FindPropertyRelative("resourceKey").stringValue == guid);

            Assert.That(found, Is.True);
        }

        [Test]
        public void MenuScreen_HasTheLauncherBoundToItsButton()
        {
            var screen = AssetDatabase.LoadAssetAtPath<GameObject>(MenuScreenPath);
            GameDebugLauncherBinder launcher = screen.GetComponentInChildren<GameDebugLauncherBinder>(true);

            Assert.That(launcher, Is.Not.Null);
            Assert.That(new SerializedObject(launcher).FindProperty("button").objectReferenceValue, Is.Not.Null);
        }
    }
}
