using System.Collections.Generic;
using Game.Bootstrap;
using Game.Loading;
using Game.Splash;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Transition;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Tests
{
    /// <summary>A game's feature set replaces the startup configs the shell's installers hold.</summary>
    public sealed class StartupConfigOverrideTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void DestroyCreatedObjects()
        {
            foreach (Object created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void SplashInstaller_WhenAFeatureSetSuppliesASplashConfig_RegistersIt()
        {
            var own = Create<SplashConfig>();
            var supplied = Create<SplashConfig>();

            Assert.That(InstallAndResolve<SplashFeatureInstaller, SplashConfig>("splashConfig", own, supplied),
                Is.SameAs(supplied));
        }

        [Test]
        public void SplashInstaller_WithoutAReplacement_RegistersItsOwn()
        {
            var own = Create<SplashConfig>();

            Assert.That(InstallAndResolve<SplashFeatureInstaller, SplashConfig>("splashConfig", own, null),
                Is.SameAs(own));
        }

        [Test]
        public void LoadingInstaller_WhenAFeatureSetSuppliesALoadingConfig_RegistersIt()
        {
            var own = Create<LoadingConfig>();
            var supplied = Create<LoadingConfig>();

            Assert.That(InstallAndResolve<LoadingFeatureInstaller, LoadingConfig>("loadingConfig", own, supplied),
                Is.SameAs(supplied));
        }

        [Test]
        public void TransitionInstaller_WhenAFeatureSetSuppliesATransitionConfig_RegistersAndPaintsWithIt()
        {
            var own = Create<TransitionConfig>();
            var supplied = Create<TransitionConfig>();
            var color = new Color(0.2f, 0.4f, 0.6f, 1f);
            using (var serialized = new SerializedObject(supplied))
            {
                serialized.FindProperty("overlayColor").colorValue = color;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            var host = new GameObject("Transition", typeof(Canvas), typeof(GraphicRaycaster));
            _created.Add(host);
            UnityTransitionSetup setup = CreateTransitionSetup(host, own, out Image overlay);
            var installer = host.AddComponent<TransitionFeatureInstaller>();
            SetReference(installer, "transitionSetup", setup);

            installer.Prepare(GameFeatureContent.Combine(new[] { CreateGameSet(supplied) }));
            var builder = new ApplicationBuilder();
            installer.Install(builder, new UnityApplicationContext(host, host.transform, true));

            Assert.That(builder.Build().Services.GetService<TransitionConfig>(), Is.SameAs(supplied));
            Assert.That(overlay.color, Is.EqualTo(color));
        }

        private static UnityTransitionSetup CreateTransitionSetup(
            GameObject host, TransitionConfig config, out Image overlay)
        {
            var visualObject = new GameObject("Visual", typeof(RectTransform), typeof(CanvasGroup));
            visualObject.transform.SetParent(host.transform, false);
            var visual = visualObject.AddComponent<UnityCanvasGroupFadeTransitionVisual>();
            var overlayObject = new GameObject("Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            overlayObject.transform.SetParent(visualObject.transform, false);
            overlay = overlayObject.GetComponent<Image>();
            SetReference(visual, "canvasGroup", visualObject.GetComponent<CanvasGroup>());
            SetReference(visual, "overlay", overlay);

            var blockerObject = new GameObject(
                "Blocker", typeof(RectTransform), typeof(CanvasRenderer), typeof(CanvasGroup), typeof(Image));
            blockerObject.transform.SetParent(host.transform, false);
            var blocker = blockerObject.AddComponent<UnityTransitionInputBlocker>();
            SetReference(blocker, "canvasGroup", blockerObject.GetComponent<CanvasGroup>());

            var setup = host.AddComponent<UnityTransitionSetup>();
            SetReference(setup, "transitionConfig", config);
            SetReference(setup, "transitionVisual", visual);
            SetReference(setup, "inputBlocker", blocker);
            return setup;
        }

        private static void SetReference(Object target, string field, Object value)
        {
            using (var serialized = new SerializedObject(target))
            {
                serialized.FindProperty(field).objectReferenceValue = value;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private TConfig InstallAndResolve<TInstaller, TConfig>(string field, TConfig own, TConfig supplied)
            where TInstaller : GameFeatureInstaller
            where TConfig : ScriptableObject
        {
            var host = new GameObject("Installer");
            _created.Add(host);
            var installer = host.AddComponent<TInstaller>();
            SetReference(installer, field, own);

            installer.Prepare(GameFeatureContent.Combine(new[] { CreateGameSet(supplied) }));
            var builder = new ApplicationBuilder();
            installer.Install(builder, new UnityApplicationContext(host, host.transform, true));
            IApplication application = builder.Build();
            return application.Services.GetService<TConfig>();
        }

        private GameFeatureSet CreateGameSet(ScriptableObject config)
        {
            var featureSet = Create<GameFeatureSet>();
            featureSet.name = "game";
            if (config == null)
            {
                return featureSet;
            }

            using (var serialized = new SerializedObject(featureSet))
            {
                SerializedProperty configs = serialized.FindProperty("configs");
                configs.arraySize = 1;
                configs.GetArrayElementAtIndex(0).objectReferenceValue = config;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return featureSet;
        }

        private T Create<T>() where T : ScriptableObject
        {
            var created = ScriptableObject.CreateInstance<T>();
            _created.Add(created);
            return created;
        }
    }
}
