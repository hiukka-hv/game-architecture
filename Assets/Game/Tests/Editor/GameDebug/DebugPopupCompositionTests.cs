using System.Linq;
using Game.GameDebug;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;

namespace Game.Tests.GameDebug
{
    public sealed class DebugPopupCompositionTests
    {
        private const string PopupPath = "Assets/Game/Presentation/Prefabs/Popups/Debug/DebugPopup.prefab";
        private const string MenuScreenPath = "Assets/Game/Presentation/Prefabs/Screens/Menu/MenuScreen.prefab";
        private const string CatalogPath = "Assets/Game/Configs/Presentation/PersistentUINavigationCatalog.asset";
        private const string PersistentPath = "Assets/Game/Scenes/Application/Persistent.unity";
        private const string MenuCatalogPath = "Assets/Game/Configs/Presentation/MenuUINavigationCatalog.asset";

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
        public void PersistentCatalog_RoutesDebugToThePopup_AndTheMenuNoLonger()
        {
            Assert.That(Routes(CatalogPath).Any(entry => entry.route == GameDebugRoutes.Debug
                && entry.key == AssetDatabase.AssetPathToGUID(PopupPath)), Is.True);
            Assert.That(Routes(MenuCatalogPath).Any(entry => entry.route == GameDebugRoutes.Debug), Is.False);
        }

        [Test]
        public void Popup_SlidesInsteadOfFading()
        {
            var popup = AssetDatabase.LoadAssetAtPath<GameObject>(PopupPath);
            Assert.That(popup.GetComponent<UnityUISlideNavigationTransition>(), Is.Not.Null);
            Assert.That(popup.GetComponent<UnityUIFadeNavigationTransition>(), Is.Null);
        }

        [Test]
        public void MenuScreen_HasNoDebugButton()
        {
            var screen = AssetDatabase.LoadAssetAtPath<GameObject>(MenuScreenPath);

            Assert.That(screen.GetComponentsInChildren<Transform>(true)
                .Any(child => child.name.StartsWith("Debug")), Is.False);
        }

        [Test]
        public void PersistentScene_HostsThePopupUnderThePullDown()
        {
            Scene scene = EditorSceneManager.OpenScene(PersistentPath, OpenSceneMode.Additive);
            try
            {
                GameDebugInstaller installer = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<GameDebugInstaller>(true)).Single();
                var pullDown = (GameDebugPullDown)new SerializedObject(installer).FindProperty("pullDown")
                    .objectReferenceValue;
                var navigation = installer.GetComponent<UnityUINavigationInstaller>();
                var serialized = new SerializedObject(navigation);
                var popupRoot = (Transform)serialized.FindProperty("popupRoot").objectReferenceValue;

                Assert.That(pullDown, Is.Not.Null);
                Assert.That(popupRoot.IsChildOf(pullDown.transform), Is.True, "the popup finds the gesture as driver");
                Assert.That(serialized.FindProperty("catalogs").GetArrayElementAtIndex(0).objectReferenceValue,
                    Is.SameAs(AssetDatabase.LoadAssetAtPath<ScriptableObject>(CatalogPath)));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static (string route, string key)[] Routes(string path)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            SerializedProperty entries = new SerializedObject(catalog).FindProperty("entries");
            return Enumerable.Range(0, entries.arraySize).Select(entries.GetArrayElementAtIndex).Select(entry =>
                (entry.FindPropertyRelative("route").stringValue,
                    entry.FindPropertyRelative("resourceKey").stringValue)).ToArray();
        }
    }
}
