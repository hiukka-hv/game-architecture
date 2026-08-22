using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Presentation.Tests
{
    public sealed class UiFeedbackContractTests
    {
        [Test]
        public void UiFeedbackCue_WhenEnumerated_PreservesStableSemanticValues()
        {
            UiFeedbackCue[] values =
                (UiFeedbackCue[])Enum.GetValues(typeof(UiFeedbackCue));

            Assert.That(
                values,
                Is.EqualTo(
                    new[]
                    {
                        UiFeedbackCue.None,
                        UiFeedbackCue.Selection,
                        UiFeedbackCue.Confirm,
                        UiFeedbackCue.Cancel,
                        UiFeedbackCue.Destructive,
                        UiFeedbackCue.Success,
                        UiFeedbackCue.Warning,
                        UiFeedbackCue.Error
                    }));
            Assert.That((int)UiFeedbackCue.None, Is.EqualTo(0));
            Assert.That((int)UiFeedbackCue.Error, Is.EqualTo(7));
        }

        [Test]
        public async Task PlayAsync_WhenCalled_ForwardsCueAndCancellationToken()
        {
            RecordingUiFeedbackService service =
                new RecordingUiFeedbackService();
            using (CancellationTokenSource cancellation =
                new CancellationTokenSource())
            {
                await service.PlayAsync(
                    UiFeedbackCue.Confirm,
                    cancellation.Token);

                Assert.That(service.CallCount, Is.EqualTo(1));
                Assert.That(service.LastCue, Is.EqualTo(UiFeedbackCue.Confirm));
                Assert.That(
                    service.LastCancellationToken,
                    Is.EqualTo(cancellation.Token));
            }
        }

        private sealed class RecordingUiFeedbackService : IUiFeedbackService
        {
            public int CallCount { get; private set; }

            public CancellationToken LastCancellationToken { get; private set; }

            public UiFeedbackCue LastCue { get; private set; }

            public Task PlayAsync(
                UiFeedbackCue cue,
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
