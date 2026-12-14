using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Presentation.Tests
{
    public sealed class UiSensoryFeedbackContractTests
    {
        [Test]
        public void UiSensoryFeedbackCue_WhenEnumerated_PreservesStableValues()
        {
            UiSensoryFeedbackCue[] values =
                (UiSensoryFeedbackCue[])Enum.GetValues(
                    typeof(UiSensoryFeedbackCue));

            Assert.That(
                values,
                Is.EqualTo(
                    new[]
                    {
                        UiSensoryFeedbackCue.None,
                        UiSensoryFeedbackCue.Selection,
                        UiSensoryFeedbackCue.Confirm,
                        UiSensoryFeedbackCue.Cancel,
                        UiSensoryFeedbackCue.Destructive,
                        UiSensoryFeedbackCue.Success,
                        UiSensoryFeedbackCue.Warning,
                        UiSensoryFeedbackCue.Error
                    }));
            Assert.That((int)UiSensoryFeedbackCue.None, Is.EqualTo(0));
            Assert.That((int)UiSensoryFeedbackCue.Error, Is.EqualTo(7));
        }

        [Test]
        public async Task PlayAsync_WhenCalled_ForwardsCueAndCancellationToken()
        {
            RecordingUiSensoryFeedbackService service =
                new RecordingUiSensoryFeedbackService();
            using (CancellationTokenSource cancellation =
                new CancellationTokenSource())
            {
                await service.PlayAsync(
                    UiSensoryFeedbackCue.Confirm,
                    cancellation.Token);

                Assert.That(service.CallCount, Is.EqualTo(1));
                Assert.That(
                    service.LastCue,
                    Is.EqualTo(UiSensoryFeedbackCue.Confirm));
                Assert.That(
                    service.LastCancellationToken,
                    Is.EqualTo(cancellation.Token));
            }
        }

        private sealed class RecordingUiSensoryFeedbackService :
            IUiSensoryFeedbackService
        {
            public int CallCount { get; private set; }

            public CancellationToken LastCancellationToken { get; private set; }

            public UiSensoryFeedbackCue LastCue { get; private set; }

            public Task PlayAsync(
                UiSensoryFeedbackCue cue,
                CancellationToken cancellationToken = default)
            {
                CallCount++;
                LastCue = cue;
                LastCancellationToken = cancellationToken;
                return Task.CompletedTask;
            }
        }
    }
}
