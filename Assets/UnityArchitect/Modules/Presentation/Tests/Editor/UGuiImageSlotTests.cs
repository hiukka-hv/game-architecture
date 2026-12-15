using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiImageSlotTests
    {
        private GameObject _root;
        private Texture2D _texture;
        private Sprite _wide;

        [SetUp]
        public void SetUp()
        {
            _texture = new Texture2D(400, 100);
            _wide = Sprite.Create(_texture, new Rect(0, 0, 400, 100), Vector2.one * 0.5f);
            _root = new GameObject("Root", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_wide);
            Object.DestroyImmediate(_texture);
        }

        [Test]
        public void Set_GivesTheArtItsProportionsInsideTheBox()
        {
            UGuiImageSlot slot = Slot(new Vector2(200f, 200f));

            slot.Set(_wide);

            Assert.That(((RectTransform)slot.transform).sizeDelta, Is.EqualTo(new Vector2(200f, 50f)));
            Assert.That(slot.Image.enabled, Is.True);
            slot.Set(null);
            Assert.That(slot.Image.enabled, Is.False);
        }

        [Test]
        public void Set_KeepsSmallArtAtItsNativeSize()
        {
            UGuiImageSlot slot = Slot(new Vector2(1000f, 1000f));

            slot.Set(_wide);

            Assert.That(((RectTransform)slot.transform).sizeDelta, Is.EqualTo(new Vector2(400f, 100f)));
        }

        [Test]
        public void LayoutChecks_FindStretchedArtAndUnstyledText()
        {
            var image = new GameObject("Stretched", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(_root.transform, false);
            image.sprite = _wide;
            ((RectTransform)image.transform).sizeDelta = new Vector2(100f, 100f);
            var text = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(_root.transform, false);

            Assert.That(UGuiLayoutChecks.StretchedImages(_root), Is.EqualTo(new[] { "Root/Stretched" }));
            Assert.That(UGuiLayoutChecks.UnstyledTexts(_root), Is.EqualTo(new[] { "Root/Label" }));
            Assert.That(UGuiLayoutChecks.SlotsWithoutDemo(_root, new[] { image }), Is.EqualTo(new[] { "Root/Stretched" }));
            image.preserveAspect = true;
            Assert.That(UGuiLayoutChecks.StretchedImages(_root), Is.Empty);
        }

        [Test]
        public void TextStyle_GivesColorAndSizes()
        {
            var style = ScriptableObject.CreateInstance<UGuiTextStyle>();
            var text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(_root.transform, false);
            SetField(style, "setColor", true);
            SetField(style, "color", Color.red);
            SetField(style, "fontSize", 60f);
            SetField(style, "fontSizeMin", 40f);

            Assert.That(style.ApplyLook(text), Is.True);
            Assert.That(text.color, Is.EqualTo(Color.red));
            Assert.That(text.enableAutoSizing, Is.True);
            Assert.That(text.fontSizeMax, Is.EqualTo(60f));
            Assert.That(text.fontSizeMin, Is.EqualTo(40f));
            Assert.That(style.ApplyLook(text), Is.False);
            Object.DestroyImmediate(style);
        }

        private UGuiImageSlot Slot(Vector2 box)
        {
            var child = new GameObject("Slot", typeof(RectTransform), typeof(Image));
            child.transform.SetParent(_root.transform, false);
            UGuiImageSlot slot = child.AddComponent<UGuiImageSlot>();
            SetField(slot, "box", box);
            return slot;
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.NonPublic).SetValue(target, value);
    }
}
