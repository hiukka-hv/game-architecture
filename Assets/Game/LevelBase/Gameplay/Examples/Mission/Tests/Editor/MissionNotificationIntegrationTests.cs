using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay;
using Game.Mission;
using Game.PlayerProgress.Tests;
using Game.Persistent.ApplicationUi.InAppNotifications;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tests.Mission
{
    public sealed class MissionNotificationIntegrationTests
    {
        private MissionConfig _config;
        private GamePlayerProgressIntegrationTests.Context _progress;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<MissionConfig>();
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("targetEnergy").intValue = 8;
            serialized.FindProperty("durationSeconds").floatValue = 45f;
            serialized.FindProperty("lowTimeWarningSeconds").floatValue = 10f;
            serialized.FindProperty("milestoneEnergyInterval").intValue = 2;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public async Task TearDown()
        {
            if (_progress != null)
            {
                await _progress.DisposeAsync();
            }
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public async Task Snapshots_WhenMissionFails_PresentTheLosePopup()
        {
            MissionSnapshotEventChannel channel =
                ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _progress = await MissionProgressFixture.CreateAsync();
            RecordingPopupService popups = new RecordingPopupService();
            MissionNotificationCoordinator coordinator =
                new MissionNotificationCoordinator(
                    _config,
                    channel,
                    new RecordingNotifications(),
                    new MissionSensoryFeedback(new RecordingSensoryService()),
                    new MissionResultRepository(_progress.Owner),
                    popups,
                    "gameplay.win",
                    "gameplay.lose",
                    new RecordingLogService());

            await coordinator.ProcessAsync(Snapshot(3, 0f, false, true, false));

            Assert.That(popups.LastRequest.Route, Is.EqualTo("gameplay.lose"));
            Assert.That(popups.LastRequest.Payload, Is.TypeOf<MissionResult>());
        }

        [Test]
        public async Task BeginAttempt_AfterAResult_PresentsTheNextAttemptsResultAndWarning()
        {
            MissionSnapshotEventChannel channel = ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _progress = await MissionProgressFixture.CreateAsync();
            var popups = new RecordingPopupService();
            var notifications = new RecordingNotifications();
            try
            {
                using (var coordinator = new MissionNotificationCoordinator(_config, channel, notifications,
                    new MissionSensoryFeedback(new RecordingSensoryService()),
                    new MissionResultRepository(_progress.Owner), popups, "gameplay.win", "gameplay.lose",
                    new RecordingLogService()))
                {
                    await coordinator.ProcessAsync(Snapshot(1, 9f, true, false, false));
                    await coordinator.ProcessAsync(Snapshot(1, 0f, false, true, false));
                    Assert.That(popups.LastRequest.Route, Is.EqualTo("gameplay.lose"));

                    coordinator.BeginAttempt();
                    await coordinator.ProcessAsync(Snapshot(1, 9f, true, false, false));
                    await coordinator.ProcessAsync(Snapshot(8, 7f, false, true, true));

                    Assert.That(popups.PresentCount, Is.EqualTo(2));
                    Assert.That(popups.LastRequest.Route, Is.EqualTo("gameplay.win"));
                    Assert.That(notifications.Shown.Count(value => value.Id.Value == "gameplay.mission.low_time"),
                        Is.EqualTo(2));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public async Task Snapshots_EmitMilestoneWarningAndCompletionFeedback()
        {
            MissionSnapshotEventChannel channel =
                ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            RecordingNotifications notifications =
                new RecordingNotifications();
            RecordingSensoryService sensory = new RecordingSensoryService();
            _progress = await MissionProgressFixture.CreateAsync();
            RecordingPopupService popups = new RecordingPopupService();
            MissionNotificationCoordinator coordinator =
                new MissionNotificationCoordinator(
                    _config,
                    channel,
                    notifications,
                    new MissionSensoryFeedback(sensory),
                    new MissionResultRepository(_progress.Owner),
                    popups,
                    "gameplay.win",
                    "gameplay.lose",
                    new RecordingLogService());

            await coordinator.ProcessAsync(
                Snapshot(2, 30f, true, false, false));
            await coordinator.ProcessAsync(
                Snapshot(2, 9f, true, false, false));
            await coordinator.ProcessAsync(
                Snapshot(8, 7f, false, true, true));
            await coordinator.ProcessAsync(
                Snapshot(8, 7f, false, true, true));

            Assert.That(
                notifications.Shown,
                Has.Exactly(2).Matches<InAppNotificationRequest>(
                    value => value.Id.Value == "gameplay.mission.milestone"));
            InAppNotificationRequest finalMilestone =
                notifications.Shown.Last(value =>
                    value.Id.Value == "gameplay.mission.milestone");
            Assert.That(finalMilestone.Arguments, Is.EqualTo(new object[]
            {
                8,
                8,
            }));
            Assert.That(
                notifications.Shown,
                Has.Exactly(1).Matches<InAppNotificationRequest>(
                    value => value.Id.Value == "gameplay.mission.low_time"));
            Assert.That(
                sensory.Cues,
                Is.EqualTo(new[]
                {
                    UiSensoryFeedbackCue.Selection,
                    UiSensoryFeedbackCue.Warning,
                    UiSensoryFeedbackCue.Selection,
                    UiSensoryFeedbackCue.Success,
                }));
            Assert.That(_progress.Save.WriteCount, Is.EqualTo(1));
            Assert.That(await _progress.Legacy.ExistsAsync(MissionLegacyProgressImporter.ResultKey), Is.False);
            Assert.That(popups.LastRequest.Route, Is.EqualTo("gameplay.win"));
            Assert.That(
                popups.LastRequest.Payload,
                Is.TypeOf<MissionResult>());
            MissionResult result =
                (MissionResult)popups.LastRequest.Payload;
            Assert.That(result.Sequence, Is.EqualTo(1L));
            Assert.That(result.Snapshot, Is.EqualTo(
                Snapshot(8, 7f, false, true, true)));
            Assert.That(result.BestRemainingSeconds, Is.EqualTo(7f));
            Assert.That(
                popups.LastMode,
                Is.EqualTo(UIPopupPresentationMode.ReplaceCurrent));

            coordinator.Deactivate();
            Assert.That(
                notifications.Dismissed,
                Does.Contain("gameplay.mission.milestone"));
            Assert.That(
                notifications.Dismissed,
                Does.Contain("gameplay.mission.low_time"));

            coordinator.Dispose();
            UnityEngine.Object.DestroyImmediate(channel);
        }

        [Test]
        public void MissionResult_WhenInputIsInvalid_RejectsConstruction()
        {
            Assert.Throws<ArgumentException>(() =>
                new MissionResult(
                    Snapshot(2, 20f, true, false, false),
                    20f));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new MissionResult(
                    Snapshot(8, 7f, false, true, true),
                    float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new MissionResult(
                    -1L,
                    Snapshot(8, 7f, false, true, true),
                    7f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Completion_WhenFeedbackOrPopupFails_RecordsOnlyOnce(bool popupFailure)
        {
            MissionSnapshotEventChannel channel = ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _progress = await MissionProgressFixture.CreateAsync();
            RecordingPopupService popups = new RecordingPopupService { Throw = popupFailure };
            try
            {
                using (MissionNotificationCoordinator coordinator = new MissionNotificationCoordinator(_config, channel,
                    new RecordingNotifications(), new MissionSensoryFeedback(new RecordingSensoryService { Throw = !popupFailure }),
                    new MissionResultRepository(_progress.Owner), popups, "gameplay.win", "gameplay.lose", new RecordingLogService()))
                {
                    MissionSnapshot completed = Snapshot(8, 7f, false, true, true);
                    if (popupFailure)
                    {
                        await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => coordinator.ProcessAsync(completed));
                        popups.Throw = false;
                    }
                    await coordinator.ProcessAsync(completed);
                    await coordinator.ProcessAsync(completed);
                    Assert.That(_progress.Save.WriteCount, Is.EqualTo(1));
                    Assert.That(popups.PresentCount, Is.EqualTo(popupFailure ? 2 : 1));
                    Assert.That(popups.LastRequest.Payload, Is.TypeOf<MissionResult>());
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public async Task Feedback_WhenDeactivatedDuringAwait_DoesNotShowStaleMilestone()
        {
            MissionSnapshotEventChannel channel = ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _progress = await MissionProgressFixture.CreateAsync();
            RecordingNotifications notifications = new RecordingNotifications();
            RecordingSensoryService sensory = new RecordingSensoryService { Gate = new TaskCompletionSource<bool>() };
            try
            {
                using (MissionNotificationCoordinator coordinator = new MissionNotificationCoordinator(_config, channel,
                    notifications, new MissionSensoryFeedback(sensory), new MissionResultRepository(_progress.Owner),
                    new RecordingPopupService(), "gameplay.win", "gameplay.lose", new RecordingLogService()))
                {
                    Task feedback = coordinator.ProcessAsync(Snapshot(2, 30f, true, false, false));
                    try
                    {
                        coordinator.Deactivate();
                    }
                    finally
                    {
                        sensory.Gate.TrySetResult(true);
                        await feedback;
                    }

                    Assert.That(notifications.Shown, Is.Empty);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public async Task Completion_WhenPersistenceFails_DoesNotRetryAmbiguousCommit()
        {
            MissionSnapshotEventChannel channel = ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _progress = await MissionProgressFixture.CreateAsync();
            RecordingPopupService popups = new RecordingPopupService();
            try
            {
                using (MissionNotificationCoordinator coordinator = new MissionNotificationCoordinator(_config, channel,
                    new RecordingNotifications(), new MissionSensoryFeedback(new RecordingSensoryService()),
                    new MissionResultRepository(_progress.Owner), popups, "gameplay.win", "gameplay.lose", new RecordingLogService()))
                {
                    MissionSnapshot completed = Snapshot(8, 7f, false, true, true);
                    _progress.Save.FailWrites = true;
                    await AsyncAssert.CatchAsync<System.IO.IOException>(() => coordinator.ProcessAsync(completed));
                    _progress.Save.FailWrites = false;
                    await AsyncAssert.CatchAsync<System.IO.IOException>(() => coordinator.ProcessAsync(completed));
                    Assert.That(_progress.Save.WriteCount, Is.Zero);
                    Assert.That(popups.PresentCount, Is.Zero);
                }
            }
            finally
            {
                _progress.Save.FailWrites = false;
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public async Task Completion_WhenReactivatedDuringFeedback_PresentsPersistedResultOnce()
        {
            MissionSnapshotEventChannel channel = ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _progress = await MissionProgressFixture.CreateAsync();
            RecordingSensoryService sensory = new RecordingSensoryService { Gate = new TaskCompletionSource<bool>() };
            RecordingPopupService popups = new RecordingPopupService();
            try
            {
                using (MissionNotificationCoordinator coordinator = new MissionNotificationCoordinator(_config, channel,
                    new RecordingNotifications(), new MissionSensoryFeedback(sensory), new MissionResultRepository(_progress.Owner),
                    popups, "gameplay.win", "gameplay.lose", new RecordingLogService()))
                {
                    coordinator.Activate();
                    MissionSnapshot completed = Snapshot(8, 7f, false, true, true);
                    Task first = coordinator.ProcessAsync(completed);
                    Task replay = Task.CompletedTask;
                    try
                    {
                        await sensory.Started.Task;
                        coordinator.Deactivate();
                        coordinator.Activate();
                        replay = coordinator.ProcessAsync(completed);
                        Assert.That(replay.IsCompleted, Is.False);
                    }
                    finally
                    {
                        sensory.Gate.TrySetResult(true);
                        await Task.WhenAll(first, replay);
                    }

                    Assert.That(_progress.Save.WriteCount, Is.EqualTo(1));
                    Assert.That(popups.PresentCount, Is.EqualTo(1));
                    Assert.That(popups.LastRequest.Payload, Is.TypeOf<MissionResult>());
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        private static MissionSnapshot Snapshot(
            int energy,
            float seconds,
            bool running,
            bool completed,
            bool successful) =>
            new MissionSnapshot(
                energy,
                8,
                seconds,
                running,
                completed,
                successful);

        private sealed class RecordingNotifications :
            IInAppNotificationService
        {
            private readonly Dictionary<InAppNotificationId, int> _issuances =
                new Dictionary<InAppNotificationId, int>();
            private int _nextIssuance;

            public List<InAppNotificationRequest> Shown { get; } =
                new List<InAppNotificationRequest>();
            public List<string> Dismissed { get; } = new List<string>();

            public IInAppNotificationHandle Show(
                InAppNotificationRequest request)
            {
                Shown.Add(request);
                int issuance = ++_nextIssuance;
                _issuances[request.Id] = issuance;
                return new RecordingHandle(this, request.Id, issuance);
            }

            public bool Dismiss(InAppNotificationId id)
            {
                bool removed = _issuances.Remove(id);
                if (removed)
                {
                    Dismissed.Add(id.Value);
                }

                return removed;
            }

            public bool IsVisible(InAppNotificationId id) =>
                _issuances.ContainsKey(id);

            private bool Dismiss(
                InAppNotificationId id,
                int issuance)
            {
                if (!_issuances.TryGetValue(id, out int current) ||
                    current != issuance)
                {
                    return false;
                }

                _issuances.Remove(id);
                Dismissed.Add(id.Value);
                return true;
            }

            private sealed class RecordingHandle :
                IInAppNotificationHandle
            {
                private RecordingNotifications _owner;
                private readonly int _issuance;

                public InAppNotificationId Id { get; }

                public RecordingHandle(
                    RecordingNotifications owner,
                    InAppNotificationId id,
                    int issuance)
                {
                    _owner = owner;
                    Id = id;
                    _issuance = issuance;
                }

                public bool Dismiss()
                {
                    RecordingNotifications owner = _owner;
                    _owner = null;
                    return owner != null && owner.Dismiss(Id, _issuance);
                }

                public void Dispose()
                {
                    Dismiss();
                }
            }
        }

        private sealed class RecordingSensoryService :
            IUiSensoryFeedbackService
        {
            public bool Throw { get; set; }
            public TaskCompletionSource<bool> Gate { get; set; }
            public TaskCompletionSource<bool> Started { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public List<UiSensoryFeedbackCue> Cues { get; } =
                new List<UiSensoryFeedbackCue>();

            public Task PlayAsync(
                UiSensoryFeedbackCue cue,
                CancellationToken cancellationToken = default)
            {
                Cues.Add(cue);
                Started.TrySetResult(true);
                return Throw ? Task.FromException(new InvalidOperationException("feedback failed")) : Gate?.Task ?? Task.CompletedTask;
            }
        }


        private sealed class RecordingPopupService : IUIPopupService
        {
            public bool Throw { get; set; }
            public int PresentCount { get; private set; }
            public UINavigationRequest LastRequest { get; private set; }
            public UIPopupPresentationMode LastMode { get; private set; }
            public string CurrentRoute => string.Empty;
            public int Depth => 0;
            public int QueuedCount => 0;
            public bool IsNavigating => false;
            public event Action Changed
            {
                add { }
                remove { }
            }

            public Task PresentAsync(
                UINavigationRequest request,
                UIPopupPresentationMode mode = UIPopupPresentationMode.Enqueue,
                CancellationToken cancellationToken = default)
            {
                PresentCount++;
                LastRequest = request;
                LastMode = mode;
                return Throw ? Task.FromException(new InvalidOperationException("popup failed")) : Task.CompletedTask;
            }

            public Task<bool> DismissAsync(string route, CancellationToken cancellationToken = default)
            {
                return DismissAsync(cancellationToken);
            }

            public Task<bool> DismissAsync(
                CancellationToken cancellationToken = default) =>
                Task.FromResult(true);

            public Task DismissAllAsync(
                bool clearQueue = true,
                CancellationToken cancellationToken = default) =>
                Task.CompletedTask;

            public UINavigationSnapshot GetSnapshot() => default;
        }

        private sealed class RecordingLogService : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message) { }
            public void Log(
                LogLevel level,
                string message,
                Exception exception) { }
        }
    }
}
