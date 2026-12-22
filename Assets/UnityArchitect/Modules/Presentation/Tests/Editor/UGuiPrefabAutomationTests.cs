using System.Linq;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Systems.Presentation.Tests
{
    public sealed class UGuiPrefabAutomationTests
    {
        private static readonly Vector2 Reference = new Vector2(1080f, 1920f);
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }
        }

        [Test]
        public void Render_FillsTheRequestedSizeWithThePrefab()
        {
            _root = CreateScreen("Screen");
            AddImage(_root.transform, "Fill", Color.red);

            Texture2D texture = UGuiPrefabRenderer.Render(
                _root, new UGuiRenderSize("Mockup", 108, 192), Reference, new string[0], new string[0], true);
            try
            {
                Assert.That(texture.width, Is.EqualTo(108));
                Assert.That(texture.height, Is.EqualTo(192));
                AssertRed(texture.GetPixel(54, 96));
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void Render_KeepsSafeAreaLayersOutOfTheNotch()
        {
            _root = CreateScreen("Screen");
            var layer = new GameObject("Content", typeof(RectTransform), typeof(UGuiSafeAreaFitter));
            layer.transform.SetParent(_root.transform, false);
            Stretch((RectTransform)layer.transform);
            AddImage(layer.transform, "Fill", Color.red);

            Texture2D texture = UGuiPrefabRenderer.Render(
                _root, new UGuiRenderSize("TallNotch", 108, 192, 20, 10), Reference, new string[0], new string[0],
                true);
            try
            {
                AssertRed(texture.GetPixel(54, 96));
                Assert.That(texture.GetPixel(54, 186).r, Is.LessThan(0.7f), "the notch stays background");
                Assert.That(texture.GetPixel(54, 4).r, Is.LessThan(0.7f), "the home indicator stays background");
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void Render_ActivatesTheRequestedChildren()
        {
            _root = CreateScreen("Popup");
            var view = new GameObject("View", typeof(RectTransform));
            view.transform.SetParent(_root.transform, false);
            Stretch((RectTransform)view.transform);
            AddImage(view.transform, "Fill", Color.red);
            view.SetActive(false);

            Texture2D texture = UGuiPrefabRenderer.Render(
                _root, new UGuiRenderSize("Mockup", 108, 192), Reference, new[] { "View" }, new string[0], true);
            try
            {
                AssertRed(texture.GetPixel(54, 96));
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void Render_DeactivatesTheRequestedChildren()
        {
            _root = CreateScreen("Popup");
            AddImage(_root.transform, "Fill", Color.red);
            AddImage(_root.transform, "Cover", Color.blue);

            Texture2D texture = UGuiPrefabRenderer.Render(
                _root, new UGuiRenderSize("Mockup", 108, 192), Reference, new string[0], new[] { "Cover" }, true);
            try
            {
                AssertRed(texture.GetPixel(54, 96));
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void Check_ReportsEachBrokenRuleWithItsCode()
        {
            _root = CreateScreen("Popup");
            AddImage(_root.transform, "Image", Color.white);
            AddImage(_root.transform, "close button", Color.white);
            AddImage(_root.transform, "Badge", Color.white).transform.localScale = new Vector3(2f, 2f, 1f);
            Image tap = AddImage(_root.transform, "PlayButton", Color.white);
            tap.gameObject.AddComponent<Button>();
            ((RectTransform)tap.transform).sizeDelta = new Vector2(40f, 40f);

            string[] codes = UGuiPrefabRules.Check(_root)
                .Select(finding => finding.code + " " + finding.path)
                .ToArray();

            Assert.That(codes, Is.EquivalentTo(new[]
            {
                "F38 Image", "D29 close button", "F34 Badge", "F30 PlayButton"
            }));
        }

        [Test]
        public void Check_LeavesTheNamesUnityGivesInsideAControlButStillMeasuresIt()
        {
            _root = CreateScreen("Popup");
            Image language = AddImage(_root.transform, "LanguageDropdown", Color.white);
            ((RectTransform)language.transform).sizeDelta = new Vector2(400f, 120f);
            Dropdown dropdown = language.gameObject.AddComponent<Dropdown>();
            Image template = AddImage(language.transform, "Template", Color.white);
            dropdown.template = (RectTransform)template.transform;
            Image item = AddImage(template.transform, "Item Background", Color.white);
            item.gameObject.AddComponent<Toggle>();
            var itemRect = (RectTransform)item.transform;
            itemRect.anchorMin = itemRect.anchorMax = new Vector2(0.5f, 0.5f);
            itemRect.sizeDelta = new Vector2(400f, 20f);
            Image volume = AddImage(_root.transform, "VolumeSlider", Color.white);
            ((RectTransform)volume.transform).sizeDelta = new Vector2(400f, 120f);
            volume.gameObject.AddComponent<Slider>();
            AddImage(volume.transform, "Fill Area", Color.white);

            string[] codes = UGuiPrefabRules.Check(_root)
                .Select(finding => finding.code + " " + finding.path)
                .ToArray();

            Assert.That(codes, Is.EquivalentTo(new[] { "F30 LanguageDropdown/Template/Item Background" }));
        }

        [Test]
        public void Size_RejectsASafeAreaOutsideTheScreen()
        {
            Assert.That(new UGuiRenderSize("Bad", 100, 100, 60, 60).Validate(), Does.Contain("safe area"));
            Assert.That(new UGuiRenderSize("Ok", 100, 100, 10, 10).Validate(), Is.Null);
        }

        private static GameObject CreateScreen(string name)
        {
            var root = new GameObject(name, typeof(RectTransform));
            Stretch((RectTransform)root.transform);
            return root;
        }

        private static Image AddImage(Transform parent, string name, Color color)
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(Image));
            child.transform.SetParent(parent, false);
            Stretch((RectTransform)child.transform);
            Image image = child.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void AssertRed(Color pixel)
        {
            Assert.That(pixel.r, Is.GreaterThan(0.9f), pixel.ToString());
            Assert.That(pixel.g, Is.LessThan(0.1f), pixel.ToString());
        }
    }
}
