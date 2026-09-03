using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay;
using Game.Persistent.ApplicationUi.InAppNotifications;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tests.Gameplay
{
    public sealed class GameplayNotificationIntegrationTests
    {
        private MissionConfig _config;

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
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public async Task Snapshots_EmitMilestoneWarningAndCompletionFeedback()
        {
            MissionSnapshotEventChannel channel =
                ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            RecordingNotifications notifications =
                new RecordingNotifications();
            RecordingSensoryService sensory = new RecordingSensoryService();
            RecordingSaveService save = new RecordingSaveService();
            RecordingPopupService popups = new RecordingPopupService();
            MissionNotificationCoordinator coordinator =
                new MissionNotificationCoordinator(
                    _config,
                    channel,
                    notifications,
                    new MissionSensoryFeedback(sensory),
                    new MissionResultRepository(save),
                    popups,
                    "gameplay.result",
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
            Assert.That(save.SaveCount, Is.EqualTo(1));
            Assert.That(save.LastKey, Is.EqualTo("gameplay_mission_best"));
            Assert.That(popups.LastRequest.Route, Is.EqualTo("gameplay.result"));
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
            public List<UiSensoryFeedbackCue> Cues { get; } =
                new List<UiSensoryFeedbackCue>();

            public Task PlayAsync(
                UiSensoryFeedbackCue cue,
                CancellationToken cancellationToken = default)
            {
                Cues.Add(cue);
                return Task.CompletedTask;
            }
        }

        private sealed class RecordingSaveService : ISaveService
        {
            private object _value;
            public int SaveCount { get; private set; }
            public string LastKey { get; private set; }

            public Task SaveAsync<TValue>(
                string key,
                TValue value,
                CancellationToken cancellationToken = default)
            {
                _value = value;
                LastKey = key;
                SaveCount++;
                return Task.CompletedTask;
            }

            public Task<TValue> LoadAsync<TValue>(
                string key,
                CancellationToken cancellationToken = default) =>
                Task.FromResult((TValue)_value);

            public Task<SaveLoadResult<TValue>> TryLoadAsync<TValue>(
                string key,
                CancellationToken cancellationToken = default) =>
                Task.FromResult(SaveLoadResult<TValue>.NotFound());

            public Task<bool> ExistsAsync(
                string key,
                CancellationToken cancellationToken = default) =>
                Task.FromResult(_value != null);

            public Task DeleteAsync(
                string key,
                CancellationToken cancellationToken = default)
            {
                _value = null;
                return Task.CompletedTask;
            }

            public Task DeleteAllAsync(
                CancellationToken cancellationToken = default) =>
                DeleteAsync(string.Empty, cancellationToken);
        }

        private sealed class RecordingPopupService : IUIPopupService
        {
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
                LastRequest = request;
                LastMode = mode;
                return Task.CompletedTask;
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
