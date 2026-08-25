using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Loading;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class LoadingFlowTests
    {
        [Test]
        public void Attach_WhenProgressWasReported_ReplaysProgressAndMessageKey()
        {
            LoadingConfig config = ScriptableObject.CreateInstance<LoadingConfig>();
            LoadingFlow flow = new LoadingFlow(config);
            RecordingPresentation presentation = new RecordingPresentation();

            try
            {
                flow.ReportProgress(0.4f, "ui.loading.enter_gameplay");

                flow.Attach(presentation);

                Assert.That(presentation.Progress, Is.EqualTo(0.4f));
                Assert.That(
                    presentation.MessageLocalizationKey,
                    Is.EqualTo("ui.loading.enter_gameplay"));
            }
            finally
            {
                flow.Dispose();
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void ReportProgress_WhenPresentationAttached_ForwardsMessageKey()
        {
            LoadingConfig config = ScriptableObject.CreateInstance<LoadingConfig>();
            LoadingFlow flow = new LoadingFlow(config);
            RecordingPresentation presentation = new RecordingPresentation();

            try
            {
                flow.Attach(presentation);

                flow.ReportProgress(0.7f, "ui.loading.return_menu");

                Assert.That(presentation.Progress, Is.EqualTo(0.7f));
                Assert.That(
                    presentation.MessageLocalizationKey,
                    Is.EqualTo("ui.loading.return_menu"));
            }
            finally
            {
                flow.Dispose();
                Object.DestroyImmediate(config);
            }
        }

        private sealed class RecordingPresentation : ILoadingPresentation
        {
            public float Progress { get; private set; }
            public string MessageLocalizationKey { get; private set; }

            public void SetProgress(
                float progress,
                string messageLocalizationKey = null)
            {
                Progress = progress;
                MessageLocalizationKey = messageLocalizationKey;
            }

            public UniTask ShowAsync(
                CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }
        }
    }
}
