using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Tests
{
    [TestFixture]
    public sealed class UnityUINavigationPopupRectTests
    {
        private GameObject _root;

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        // A prefab whose root Canvas drove its RectTransform can be saved with scale 0 and a corner pivot.
        [Test]
        public void Normalize_FillsTheRootAndTheVisualRootWhateverThePrefabSaved()
        {
            _root = new GameObject("Popup", typeof(RectTransform), typeof(Canvas));
            var view = new GameObject("View", typeof(RectTransform));
            view.transform.SetParent(_root.transform, false);
            var popup = _root.AddComponent<UnityUINavigationPopup>();
            typeof(UnityUINavigationTarget).GetField("visualRoot", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(popup, view);
            var root = (RectTransform)_root.transform;
            root.localScale = Vector3.zero;
            root.pivot = Vector2.zero;
            var viewRect = (RectTransform)view.transform;
            viewRect.localScale = new Vector3(2f, 2f, 2f);

            popup.NormalizeRuntimeRectTransform();

            foreach (RectTransform rect in new[] { root, viewRect })
            {
                Assert.That(rect.localScale, Is.EqualTo(Vector3.one), rect.name);
                Assert.That(rect.anchorMin, Is.EqualTo(Vector2.zero), rect.name);
                Assert.That(rect.anchorMax, Is.EqualTo(Vector2.one), rect.name);
                Assert.That(rect.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)), rect.name);
                Assert.That(rect.sizeDelta, Is.EqualTo(Vector2.zero), rect.name);
            }
        }
    }
}
