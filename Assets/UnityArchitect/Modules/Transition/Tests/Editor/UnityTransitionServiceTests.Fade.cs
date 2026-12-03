using System;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace UnityArchitect.Platforms.Unity.Transition.Tests
{
    public sealed partial class UnityTransitionServiceTests
    {
        [Test]
        [Timeout(5000)]
        public async Task Fade_WhenCancelledBeforeCompletion_RestoresInitialAlpha()
        {
            _canvasObject = new GameObject("Fade Test", typeof(RectTransform), typeof(CanvasGroup));
            CanvasGroup group = _canvasObject.GetComponent<CanvasGroup>();
            UnityCanvasGroupFadeTransitionVisual visual = _canvasObject.AddComponent<UnityCanvasGroupFadeTransitionVisual>();
            FieldInfo field = typeof(UnityCanvasGroupFadeTransitionVisual).GetField("canvasGroup", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(visual, group);
            const float initialAlpha = 0.25f;
            group.alpha = initialAlpha;

            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task run = visual.CoverAsync(60f, source.Token).AsTask();
                try
                {
                    Assert.That(run.IsCompleted, Is.False);
                    source.Cancel();
                    Assert.That(await CaptureFailureAsync(run), Is.InstanceOf<OperationCanceledException>());
                    Assert.That(group.alpha, Is.EqualTo(initialAlpha));
                }
                finally
                {
                    source.Cancel();
                    await CaptureFailureAsync(run);
                }
            }
        }

        [Test]
        [Timeout(5000)]
        public async Task Fade_WhenAlreadyAtTarget_CompletesWithoutAnimating()
        {
            _canvasObject = new GameObject("Fade Test", typeof(RectTransform), typeof(CanvasGroup));
            CanvasGroup group = _canvasObject.GetComponent<CanvasGroup>();
            UnityCanvasGroupFadeTransitionVisual visual = _canvasObject.AddComponent<UnityCanvasGroupFadeTransitionVisual>();
            FieldInfo field = typeof(UnityCanvasGroupFadeTransitionVisual).GetField("canvasGroup", BindingFlags.Instance | BindingFlags.NonPublic);
            field.SetValue(visual, group);
            group.alpha = 1f;

            await visual.CoverAsync(60f).AsTask();

            Assert.That(group.alpha, Is.EqualTo(1f));
        }
    }
}
