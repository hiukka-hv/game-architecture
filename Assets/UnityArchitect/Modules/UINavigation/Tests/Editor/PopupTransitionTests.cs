using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.UINavigation.Tests
{
    // A popup follows the shared transition config except for the fields it overrides.
    [TestFixture]
    public sealed class PopupTransitionTests
    {
        private static readonly PopupTransitionSettings Pop =
            new PopupTransitionSettings(PopupTransitionStyle.Pop, 0.3f, 0.15f, 0.2f, 0.8f, 1.7f, 0.9f);

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            _created.ForEach(Object.DestroyImmediate);
            _created.Clear();
        }

        [Test]
        public void Overrides_ReplaceOnlyTheTickedFields()
        {
            var overrides = new PopupTransitionOverrides
            {
                overrideEnterDuration = true,
                overrideOvershoot = true,
                values = new PopupTransitionSettings(PopupTransitionStyle.Fade, 0.45f, 9f, 9f, 9f, 2.4f, 9f),
            };

            PopupTransitionSettings result = overrides.Apply(Pop);

            Assert.That(result.Style, Is.EqualTo(PopupTransitionStyle.Pop));
            Assert.That(result.EnterDuration, Is.EqualTo(0.45f));
            Assert.That(result.Overshoot, Is.EqualTo(2.4f));
            Assert.That(result.ExitDuration, Is.EqualTo(0.15f));
            Assert.That(result.StartScale, Is.EqualTo(0.8f));
            Assert.That(new PopupTransitionOverrides().Apply(Pop), Is.EqualTo(Pop));
        }

        [Test]
        public void Configure_TakesTheSharedConfigOrFallsBackToTheDefaultFade()
        {
            UnityUIPopupNavigationTransition transition = CreateTransition();
            transition.Configure(new Services(Track(PopupTransitionConfig.Create(Pop))));
            Assert.That(transition.Settings, Is.EqualTo(Pop));

            transition.Configure(new Services(null));
            Assert.That(transition.Settings, Is.EqualTo(PopupTransitionSettings.Default));
            Assert.That(PopupTransitionSettings.Default.Style, Is.EqualTo(PopupTransitionStyle.Fade));
        }

        [Test]
        public void PopScale_StartsSmallOvershootsAndSettles()
        {
            Assert.That(Pop.EnterScaleAt(0f), Is.EqualTo(0.8f).Within(1e-5f));
            Assert.That(Pop.EnterScaleAt(0.7f), Is.GreaterThan(1f), "the panel grows past its size before settling");
            Assert.That(Pop.EnterScaleAt(1f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(Pop.ExitScaleAt(0f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(Pop.ExitScaleAt(1f), Is.EqualTo(0.9f).Within(1e-5f));
        }

        [TestCase(-0.1f, 0.8f)]
        [TestCase(float.NaN, 0.8f)]
        [TestCase(0.3f, 0f)]
        public void Validate_RejectsValuesThatCannotAnimate(float enter, float startScale)
        {
            var settings = new PopupTransitionSettings(PopupTransitionStyle.Pop, enter, 0.15f, 0.2f, startScale, 1.7f, 0.9f);
            Assert.Throws<InvalidOperationException>(() => settings.Validate("test"));
        }

        [Test]
        public async Task Pop_ScalesOnlyThePanelAndEndsShownThenHiddenAtItsSize()
        {
            UnityUIPopupNavigationTransition transition = CreateTransition(out CanvasGroup group, out RectTransform panel);
            var instant = new PopupTransitionSettings(PopupTransitionStyle.Pop, 0f, 0f, 0f, 0.8f, 1.7f, 0.9f);
            transition.Configure(new Services(Track(PopupTransitionConfig.Create(instant))));

            await transition.EnterAsync(group);
            Assert.That(group.alpha, Is.EqualTo(1f));
            Assert.That(panel.localScale, Is.EqualTo(Vector3.one));
            Assert.That(group.transform.localScale, Is.EqualTo(Vector3.one), "the backdrop never scales");

            await transition.ExitAsync(group);
            Assert.That(group.alpha, Is.EqualTo(0f));
            Assert.That(panel.localScale, Is.EqualTo(Vector3.one), "the hidden panel waits at its size");
        }

        private UnityUIPopupNavigationTransition CreateTransition() => CreateTransition(out _, out _);

        private UnityUIPopupNavigationTransition CreateTransition(out CanvasGroup group, out RectTransform panel)
        {
            var root = new GameObject("Popup", typeof(RectTransform), typeof(CanvasGroup));
            var panelObject = new GameObject("Panel", typeof(RectTransform));
            panelObject.transform.SetParent(root.transform, false);
            Track(root);
            group = root.GetComponent<CanvasGroup>();
            panel = (RectTransform)panelObject.transform;
            var transition = root.AddComponent<UnityUIPopupNavigationTransition>();
            typeof(UnityUIPopupNavigationTransition)
                .GetField("panel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(transition, panel);
            return transition;
        }

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }

        private sealed class Services : IServiceProvider
        {
            private readonly PopupTransitionConfig _config;

            public Services(PopupTransitionConfig config) => _config = config;

            public object GetService(Type serviceType) =>
                serviceType == typeof(PopupTransitionConfig) ? _config : null;
        }
    }
}
