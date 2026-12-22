using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.UINavigation.Editor;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Tests
{
    public sealed class UINavigationPopupAutomationTests
    {
        private const string TempFolder = "Assets/UINavigationAutomationTestTemp";

        [TearDown]
        public void TearDown()
        {
            if (AssetDatabase.IsValidFolder(TempFolder))
            {
                AssetDatabase.DeleteAsset(TempFolder);
            }
        }

        [Test]
        public void Placement_AcceptsAFunctionFolderOfAProject()
        {
            Assert.That(UINavigationPopupPlacement.Validate("Assets/Game/Shell/Menu/DailyGift", "DailyGiftPopup"),
                Is.Null);
            Assert.That(UINavigationPopupPlacement.PrefabPath("Assets/Game/Shell/Menu/DailyGift/", "DailyGiftPopup"),
                Is.EqualTo("Assets/Game/Shell/Menu/DailyGift/Prefabs/DailyGiftPopup.prefab"));
        }

        [TestCase("Assets/Game/UI/Popups/DailyGift", "DailyGiftPopup", "D13/D16")]
        [TestCase("Assets/Game/Shell/Menu/Popups", "DailyGiftPopup", "D13/D16")]
        [TestCase("Assets/Game/Shell/Menu/dailyGift", "DailyGiftPopup", "D1")]
        [TestCase("Assets/Game/Shell/Menu/DailyGift", "daily gift", "D1")]
        [TestCase("Assets/Popups/DailyGift", "DailyGiftPopup", "D13")]
        [TestCase("Assets/Game/Shell", "DailyGiftPopup", "D13")]
        public void Placement_RejectsFoldersAndNamesThatBreakTheRules(string folder, string name, string code)
        {
            Assert.That(UINavigationPopupPlacement.Validate(folder, name), Does.StartWith(code + ":"));
        }

        [Test]
        public void CreatePopupRoot_EnablesTheTextShaderChannels()
        {
            GameObject root = CreateRoot(typeof(UnityUIPopupNavigationTransition));
            try
            {
                Assert.That(root.GetComponent<Canvas>().additionalShaderChannels,
                    Is.EqualTo(UINavigationPopupStandard.TextChannels));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Standard_AcceptsTheShellSettingsPopup()
        {
            Assert.That(UINavigationPopupStandard.Check("Assets/Game/Shell/Menu/Settings/Prefabs/SettingsPopup.prefab"),
                Is.Empty);
        }

        [Test]
        public void Standard_ReportsAMissingTransitionAndAddress()
        {
            AssetDatabase.CreateFolder("Assets", "UINavigationAutomationTestTemp");
            GameObject root = CreateRoot(null);
            string path = TempFolder + "/TestPopup.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);

            List<string> findings = UINavigationPopupStandard.Check(path);

            Assert.That(findings, Has.Count.EqualTo(2), string.Join("\n", findings));
            Assert.That(findings[0], Does.StartWith("F39").And.Contain("transition"));
            Assert.That(findings[1], Does.StartWith("D10"));
        }

        private static GameObject CreateRoot(System.Type transitionType) =>
            UINavigationPopupAuthoringService.CreatePopupRoot(new UINavigationPopupAuthoringRequest(
                UINavigationPopupAuthoringMode.NavigationOnly, null, "TestPopup", "test-popup",
                "Assets/TestPopup.prefab", "TestPopup", null, typeof(UnityUINavigationPopup), null, null,
                transitionType, UINavigationLoadPolicy.ReleaseOnDismiss, UINavigationPreloadMode.None));
    }
}
