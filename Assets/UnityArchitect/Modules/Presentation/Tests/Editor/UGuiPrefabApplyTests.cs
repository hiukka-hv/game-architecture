using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Systems.Presentation.Tests
{
    public sealed class UGuiPrefabApplyTests
    {
        private const string TempFolder = "Assets/PrefabApplyTestTemp";
        private const string Panel = TempFolder + "/Prefabs/TestPanel.prefab";

        [TearDown]
        public void TearDown()
        {
            if (AssetDatabase.IsValidFolder(TempFolder))
            {
                AssetDatabase.DeleteAsset(TempFolder);
            }
        }

        [Test]
        public void Create_BuildsAUiPrefabFromOperations()
        {
            UnityAutomationCommandResult result = Apply(
                $"{{\"prefab\":\"{Panel}\",\"create\":true,\"ui\":true,\"createFolders\":true,\"operations\":[" +
                "{\"op\":\"add\",\"name\":\"Header\"}," +
                "{\"op\":\"component\",\"path\":\"Header\",\"component\":\"UnityEngine.UI.Image\"}," +
                "{\"op\":\"rect\",\"path\":\"TestPanel/Header\",\"anchorMin\":\"0,1\",\"anchorMax\":\"1,1\"," +
                "\"pivot\":\"0.5,1\",\"sizeDelta\":\"0,200\"}," +
                "{\"op\":\"set\",\"path\":\"Header\",\"component\":\"Image\"," +
                "\"values\":[{\"property\":\"m_RaycastTarget\",\"value\":\"false\"}]}]}");

            var header = (RectTransform)AssetDatabase.LoadAssetAtPath<GameObject>(Panel).transform.Find("Header");
            Assert.That(result.Passed, result.Message + result.OutputJson);
            Assert.That(header.anchorMin, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(header.sizeDelta, Is.EqualTo(new Vector2(0f, 200f)));
            Assert.That(header.GetComponent<Image>().raycastTarget, Is.False);
        }

        [Test]
        public void Change_SavesNothingWhenOneOperationFails()
        {
            CreatePanel("Title");

            UnityAutomationCommandResult result = Apply(
                $"{{\"prefab\":\"{Panel}\",\"operations\":[" +
                "{\"op\":\"rename\",\"path\":\"Title\",\"name\":\"Heading\"}," +
                "{\"op\":\"remove\",\"path\":\"Missing\"}]}");

            Assert.That(result.Passed, Is.False);
            Assert.That(result.Message, Does.StartWith("Operation 2 (remove)").And.Contain("Nothing was saved"));
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(Panel).transform.Find("Title"), Is.Not.Null);
        }

        [Test]
        public void Change_FailsOnlyOnFindingsItAdds()
        {
            CreatePanel("Image");

            UnityAutomationCommandResult kept = Apply(
                $"{{\"prefab\":\"{Panel}\",\"operations\":[{{\"op\":\"add\",\"name\":\"Badge\"}}]}}");
            UnityAutomationCommandResult added = Apply(
                $"{{\"prefab\":\"{Panel}\",\"operations\":[{{\"op\":\"set\",\"path\":\"Badge\"," +
                "\"component\":\"RectTransform\",\"values\":[{\"property\":\"m_LocalScale\",\"value\":\"2,2,1\"}]}]}");

            Assert.That(kept.Passed, kept.Message);
            Assert.That(kept.OutputJson, Does.Contain("\"code\":\"F38\""));
            Assert.That(added.Passed, Is.False);
            Assert.That(added.Message, Does.Contain("1 are new"));
        }

        [Test]
        public void Variant_KeepsTheBaseAndRefusesToRemoveItsChildren()
        {
            CreatePanel("Title");
            string variant = TempFolder + "/Prefabs/TestPanelWide.prefab";
            string holder = TempFolder + "/Prefabs/TestHolder.prefab";

            UnityAutomationCommandResult removed = Apply(
                $"{{\"prefab\":\"{variant}\",\"variantOf\":\"{Panel}\",\"operations\":[" +
                "{\"op\":\"remove\",\"path\":\"Title\"}]}");
            UnityAutomationCommandResult created = Apply(
                $"{{\"prefab\":\"{variant}\",\"variantOf\":\"{Panel}\",\"operations\":[" +
                "{\"op\":\"rect\",\"path\":\"Title\",\"sizeDelta\":\"600,100\"}]}");
            UnityAutomationCommandResult nested = Apply(
                $"{{\"prefab\":\"{holder}\",\"create\":true,\"ui\":true,\"operations\":[" +
                $"{{\"op\":\"instance\",\"source\":\"{Panel}\",\"name\":\"MainPanel\"}}]}}");

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Panel);
            Assert.That(removed.Message, Does.Contain("nested prefab"));
            Assert.That(created.Passed, created.Message);
            var variantRoot = AssetDatabase.LoadAssetAtPath<GameObject>(variant);
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(variantRoot), Is.EqualTo(source));
            Assert.That(nested.Passed, nested.Message);
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(
                AssetDatabase.LoadAssetAtPath<GameObject>(holder).transform.Find("MainPanel").gameObject),
                Is.EqualTo(source));
        }

        [TestCase("Assets/PrefabApplyTestTemp/Prefabs/test panel.prefab", "D1")]
        [TestCase("Packages/X/Panel.prefab", "is not a path such as")]
        public void Create_RejectsAPathThatBreaksTheRules(string path, string expected)
        {
            UnityAutomationCommandResult result = Apply($"{{\"prefab\":\"{path}\",\"create\":true}}");

            Assert.That(result.Message, Does.Contain(expected));
        }

        private static void CreatePanel(string child)
        {
            UnityAutomationCommandResult result = Apply(
                $"{{\"prefab\":\"{Panel}\",\"create\":true,\"ui\":true,\"createFolders\":true,\"operations\":[" +
                $"{{\"op\":\"add\",\"name\":\"{child}\"}}]}}");
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(Panel), Is.Not.Null, result.Message);
        }

        private static UnityAutomationCommandResult Apply(string json) => new UGuiPrefabApplyCommand().Execute(json);
    }
}
