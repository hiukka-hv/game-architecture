using System;
using System.Reflection;
using Game.Editor;
using Game.Splash;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests
{
    public sealed class SplashBrandingTests
    {
        [Test]
        public void ApplyBranding_WhenIconChanges_ReusesAndReleasesOnlyOwnedSprites()
        {
            GameObject root = new GameObject("Splash Branding Test", typeof(RectTransform));
            root.SetActive(false);
            Texture2D first = new Texture2D(8, 8);
            Texture2D second = new Texture2D(16, 8);
            try
            {
                SplashView view = root.AddComponent<SplashView>();
                CanvasGroup canvas = root.AddComponent<CanvasGroup>();
                Component image = CreateGraphic(root, "UnityEngine.UI.Image, UnityEngine.UI");
                Component title = CreateGraphic(root, "TMPro.TextMeshProUGUI, Unity.TextMeshPro");
                using (SerializedObject serialized = new SerializedObject(view))
                {
                    serialized.FindProperty("canvasGroup").objectReferenceValue = canvas;
                    serialized.FindProperty("iconImage").objectReferenceValue = image;
                    serialized.FindProperty("nameText").objectReferenceValue = title;
                    serialized.FindProperty("iconTransform").objectReferenceValue = image.transform;
                    serialized.FindProperty("nameTransform").objectReferenceValue = title.transform;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                view.ApplyBranding(first);
                Sprite sprite = (Sprite)image.GetType().GetProperty("sprite").GetValue(image);
                Assert.That(sprite.texture, Is.SameAs(first));
                Assert.That(image.GetType().GetProperty("preserveAspect").GetValue(image), Is.True);
                Assert.That(title.GetType().GetProperty("text").GetValue(title),
                    Is.EqualTo(Application.productName));
                Assert.That(title.GetType().GetProperty("richText").GetValue(title), Is.False);
                Assert.That(title.GetType().GetProperty("enableAutoSizing").GetValue(title), Is.True);

                view.ApplyBranding(first);
                Assert.That(image.GetType().GetProperty("sprite").GetValue(image), Is.SameAs(sprite));
                view.ApplyBranding(second);
                Assert.That(sprite == null, Is.True, "The replaced Sprite must be destroyed.");
                Sprite replacement = (Sprite)image.GetType().GetProperty("sprite").GetValue(image);
                Assert.That(replacement.texture, Is.SameAs(second));

                view.ApplyBranding(null);
                Assert.That(replacement == null, Is.True);
                Assert.That(((Behaviour)image).enabled, Is.False, "No white placeholder is drawn.");
                Assert.That(first != null && second != null, Is.True,
                    "The view must not destroy shared Player Settings textures.");

                view.ApplyBranding(first);
                Sprite finalSprite = (Sprite)image.GetType().GetProperty("sprite").GetValue(image);
                // Inactive objects do not receive SendMessage. Invoke the cleanup contract;
                // this Edit Mode check does not claim Unity lifecycle dispatch coverage.
                InvokeDestroyCleanup(view);
                InvokeDestroyCleanup(view);
                Assert.That(finalSprite == null, Is.True);
                Assert.That(first != null, Is.True);
            }
            finally
            {
                InvokeDestroyCleanup(root.GetComponent<SplashView>());
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void SelectLargest_WhenSlotsContainNulls_SelectsLargestAssignedImage()
        {
            Texture2D small = new Texture2D(8, 8);
            Texture2D large = new Texture2D(32, 16);
            try
            {
                Assert.That(
                    SplashBrandingSynchronizer.SelectLargest(new[] { null, small, large, small }),
                    Is.SameAs(large));
            }
            finally
            {
                Object.DestroyImmediate(small);
                Object.DestroyImmediate(large);
            }
        }

        [Test]
        public void SelectLargest_WhenNoIconIsAssigned_ReturnsNull()
        {
            Assert.That(SplashBrandingSynchronizer.SelectLargest(null), Is.Null);
            Assert.That(SplashBrandingSynchronizer.SelectLargest(new Texture2D[] { null }), Is.Null);
        }

        [Test]
        public void ApplyIcon_WhenRepeatedOrRemoved_UpdatesOnlyDerivedIcon()
        {
            SplashConfig config = ScriptableObject.CreateInstance<SplashConfig>();
            Texture2D texture = new Texture2D(8, 8);
            try
            {
                bool enabled = config.Enabled;
                float duration = config.MinimumDisplayDuration;
                Assert.That(SplashBrandingSynchronizer.ApplyIcon(config, texture), Is.True);
                Assert.That(config.ApplicationIcon, Is.SameAs(texture));
                Assert.That(SplashBrandingSynchronizer.ApplyIcon(config, texture), Is.False);
                Assert.That(SplashBrandingSynchronizer.ApplyIcon(config, null), Is.True);
                Assert.That(config.ApplicationIcon, Is.Null);
                Assert.That(SplashBrandingSynchronizer.ApplyIcon(config, null), Is.False);
                Assert.That(config.Enabled, Is.EqualTo(enabled));
                Assert.That(config.MinimumDisplayDuration, Is.EqualTo(duration));
                Assert.That(texture != null, Is.True, "The cache does not own the source texture.");
            }
            finally
            {
                Object.DestroyImmediate(config);
                Object.DestroyImmediate(texture);
            }
        }

        private static void InvokeDestroyCleanup(SplashView view)
        {
            if (view == null)
            {
                return;
            }

            MethodInfo cleanup = typeof(SplashView).GetMethod(
                "OnDestroy",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(cleanup, Is.Not.Null);
            cleanup.Invoke(view, null);
        }

        private static Component CreateGraphic(GameObject root, string qualifiedType)
        {
            Type type = Type.GetType(qualifiedType, true);
            GameObject child = new GameObject(type.Name, typeof(RectTransform));
            child.transform.SetParent(root.transform, false);
            return child.AddComponent(type);
        }
    }
}
