using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Systems.UINavigation;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Tests
{
    [TestFixture]
    public sealed class UnityUINavigationTransitionInputTests
    {
        private const string TestRoute = "screens/test";
        private GameObject _root;

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        // Controls keep their look while a target shows or hides: only raycasts stop during the transition.
        [Test]
        public async Task Transitions_BlockRaycastsButKeepTheGroupInteractable()
        {
            _root = new GameObject("Screen", typeof(RectTransform), typeof(CanvasGroup));
            var target = _root.AddComponent<TestScreen>();
            var transition = _root.AddComponent<RecordingTransition>();
            typeof(UnityUINavigationTarget).GetField("transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(target, transition);
            var context = new UINavigationContext(new UINavigationRequest(TestRoute), UINavigationLayer.Screen,
                UINavigationOperation.Push, 0);
            CanvasGroup group = _root.GetComponent<CanvasGroup>();

            await target.EnterAsync(context);
            Assert.That(group.interactable && group.blocksRaycasts, Is.True, "entered");
            await target.ExitAsync(context);

            Assert.That(transition.Seen, Is.EqualTo(new[] { "enter True False", "exit True False" }));
            Assert.That(group.interactable || group.blocksRaycasts, Is.False, "hidden");
        }

        private sealed class TestScreen : UnityUINavigationTarget
        {
            protected override string AuthoredRoute => TestRoute;

            public override UINavigationLayer Layer => UINavigationLayer.Screen;
        }

        private sealed class RecordingTransition : UnityUINavigationTransition
        {
            public List<string> Seen { get; } = new List<string>();

            public override UniTask EnterAsync(CanvasGroup canvasGroup, CancellationToken cancellationToken = default)
            {
                Seen.Add($"enter {canvasGroup.interactable} {canvasGroup.blocksRaycasts}");
                return UniTask.CompletedTask;
            }

            public override UniTask ExitAsync(CanvasGroup canvasGroup, CancellationToken cancellationToken = default)
            {
                Seen.Add($"exit {canvasGroup.interactable} {canvasGroup.blocksRaycasts}");
                return UniTask.CompletedTask;
            }
        }
    }
}
