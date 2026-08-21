using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.LocalNotifications;
using UnityArchitect.Systems.LocalNotifications;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.LocalNotifications.Tests
{
    public sealed class LocalNotificationsTests
    {
        private readonly List<IDisposable> _disposables =
            new List<IDisposable>();
        private readonly List<UnityEngine.Object> _unityObjects =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _disposables.Count - 1;
                 index >= 0;
                 index--)
            {
                _disposables[index].Dispose();
            }

            _disposables.Clear();

            for (int index = _unityObjects.Count - 1;
                 index >= 0;
                 index--)
            {
                UnityEngine.Object.DestroyImmediate(_unityObjects[index]);
            }

            _unityObjects.Clear();
        }

        [Test]
        public void Request_RejectsInvalidLogicalId()
        {
            Assert.Throws<ArgumentException>(
                () => new LocalNotificationRequest(
                    "invalid id",
                    "Title",
                    "Body",
                    LocalNotificationSchedule.After(
                        TimeSpan.FromMinutes(1))));
        }

        [Test]
        public void Request_NormalizesStableGroupKey()
        {
            var request = new LocalNotificationRequest(
                "daily_reward",
                "Reward",
                "Reward ready",
                LocalNotificationSchedule.After(TimeSpan.FromMinutes(1)),
                group: "  daily_rewards  ");

            Assert.That(request.Group, Is.EqualTo("daily_rewards"));
        }

        [Test]
        public void Request_RejectsGroupWithWhitespace()
        {
            Assert.Throws<ArgumentException>(
                () => new LocalNotificationRequest(
                    "daily_reward",
                    "Reward",
                    "Reward ready",
                    LocalNotificationSchedule.After(TimeSpan.FromMinutes(1)),
                    group: "daily rewards"));
        }

        [Test]
        public void Schedule_RejectsPastAbsoluteTime()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => LocalNotificationSchedule.At(
                    DateTimeOffset.UtcNow.AddMinutes(-1)));
        }

        [Test]
        public void Content_NormalizesReusableText()
        {
            var content = new LocalNotificationContent(
                "  Energy Full  ",
                "  Your energy is ready.  ");

            Assert.That(content.Title, Is.EqualTo("Energy Full"));
            Assert.That(
                content.Body,
                Is.EqualTo("Your energy is ready."));
        }

        [Test]
        public void Template_CreatesRequestFromReusableDefaults()
        {
            LocalNotificationTemplate template = CreateTemplate(
                "energy_full",
                "Energy Full",
                "Your energy is ready.");

            LocalNotificationRequest request = template.CreateRequest(
                LocalNotificationSchedule.After(TimeSpan.FromMinutes(1)),
                "slot_a");

            Assert.That(request.Id, Is.EqualTo("energy_full"));
            Assert.That(request.Title, Is.EqualTo("Energy Full"));
            Assert.That(
                request.Body,
                Is.EqualTo("Your energy is ready."));
            Assert.That(request.Payload, Is.EqualTo("slot_a"));
        }

        [Test]
        public void Template_DailyPresetCreatesDailyRequest()
        {
            LocalNotificationTemplate template = CreateTemplate(
                "daily_reward",
                "Daily Reward",
                "Your reward is ready.");
            SetSchedule(
                template,
                LocalNotificationSchedulePresetKind.Daily,
                schedule =>
                {
                    schedule.FindPropertyRelative("dailyHour").intValue = 8;
                    schedule.FindPropertyRelative("dailyMinute").intValue = 30;
                });

            LocalNotificationRequest request = template.CreateRequest();

            Assert.That(
                request.Schedule.Kind,
                Is.EqualTo(LocalNotificationScheduleKind.DailyLocalTime));
            Assert.That(request.Schedule.Hour, Is.EqualTo(8));
            Assert.That(request.Schedule.Minute, Is.EqualTo(30));
        }

        [Test]
        public void Template_DelayPresetCreatesDelayedRequest()
        {
            LocalNotificationTemplate template = CreateTemplate(
                "energy_full",
                "Energy Full",
                "Your energy is ready.");
            SetSchedule(
                template,
                LocalNotificationSchedulePresetKind.Delay,
                schedule =>
                {
                    schedule.FindPropertyRelative("delayDays").intValue = 1;
                    schedule.FindPropertyRelative("delayHours").intValue = 2;
                    schedule.FindPropertyRelative("delayMinutes").intValue = 3;
                });

            LocalNotificationRequest request = template.CreateRequest();

            Assert.That(
                request.Schedule.Delay,
                Is.EqualTo(new TimeSpan(1, 2, 3, 0)));
        }

        [Test]
        public void Template_DelayPresetRejectsNegativeSegments()
        {
            LocalNotificationTemplate template = CreateTemplate(
                "energy_full",
                "Energy Full",
                "Your energy is ready.");
            SetSchedule(
                template,
                LocalNotificationSchedulePresetKind.Delay,
                schedule =>
                {
                    schedule.FindPropertyRelative("delayDays").intValue = -1;
                    schedule.FindPropertyRelative("delayHours").intValue = 0;
                    schedule.FindPropertyRelative("delayMinutes").intValue = 0;
                });

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => template.CreateRequest());

            Assert.That(exception.Message, Does.Contain("cannot be negative"));
        }

        [Test]
        public void Template_DelayPresetRejectsOutOfRangeSegments()
        {
            LocalNotificationTemplate template = CreateTemplate(
                "energy_full",
                "Energy Full",
                "Your energy is ready.");
            SetSchedule(
                template,
                LocalNotificationSchedulePresetKind.Delay,
                schedule =>
                {
                    schedule.FindPropertyRelative("delayDays").intValue = 0;
                    schedule.FindPropertyRelative("delayHours").intValue = 24;
                    schedule.FindPropertyRelative("delayMinutes").intValue = 0;
                });

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => template.CreateRequest());

            Assert.That(exception.Message, Does.Contain("cannot exceed 23"));
        }

        [Test]
        public void Template_ScheduledPresetCreatesFutureLocalRequest()
        {
            LocalNotificationTemplate template = CreateTemplate(
                "event_start",
                "Event Start",
                "The event is ready.");
            DateTime tomorrow = DateTime.Today.AddDays(1).AddHours(10);
            SetSchedule(
                template,
                LocalNotificationSchedulePresetKind.Scheduled,
                schedule =>
                {
                    schedule.FindPropertyRelative("scheduledYear").intValue =
                        tomorrow.Year;
                    schedule.FindPropertyRelative("scheduledMonth").intValue =
                        tomorrow.Month;
                    schedule.FindPropertyRelative("scheduledDay").intValue =
                        tomorrow.Day;
                    schedule.FindPropertyRelative("scheduledHour").intValue =
                        tomorrow.Hour;
                    schedule.FindPropertyRelative("scheduledMinute").intValue =
                        tomorrow.Minute;
                });

            LocalNotificationRequest request = template.CreateRequest();

            Assert.That(
                request.Schedule.Kind,
                Is.EqualTo(LocalNotificationScheduleKind.DateTime));
            Assert.That(request.Schedule.FireTime, Is.GreaterThan(DateTimeOffset.Now));
        }

        [Test]
        public void Template_RuntimePresetRequiresExplicitSchedule()
        {
            LocalNotificationTemplate template = CreateTemplate(
                "energy_full",
                "Energy Full",
                "Your energy is ready.");

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => template.CreateRequest());

            Assert.That(exception.Message, Does.Contain("Supply a"));
            Assert.DoesNotThrow(
                () => template.CreateRequest(
                    LocalNotificationSchedule.After(
                        TimeSpan.FromMinutes(1))));
        }

        [Test]
        public async Task Reference_SchedulesTemplateDefaultPreset()
        {
            var provider = new RecordingNotificationProvider
            {
                Authorization = LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService service = CreateService(provider);
            LocalNotificationTemplate template = CreateTemplate(
                "daily_reward",
                "Daily Reward",
                "Your reward is ready.");
            SetSchedule(
                template,
                LocalNotificationSchedulePresetKind.Daily,
                schedule =>
                {
                    schedule.FindPropertyRelative("dailyHour").intValue = 9;
                    schedule.FindPropertyRelative("dailyMinute").intValue = 15;
                });

            LocalNotificationOperationResult result =
                await service.ScheduleAsync(
                    new LocalNotificationReference(template));

            Assert.That(result.Success, Is.True);
            Assert.That(provider.Scheduled, Has.Count.EqualTo(1));
            Assert.That(
                provider.Scheduled[0].Notification.Schedule.Kind,
                Is.EqualTo(LocalNotificationScheduleKind.DailyLocalTime));
        }

        [Test]
        public async Task Reference_SchedulesOverrideAndCancelsByStableId()
        {
            var provider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService service = CreateService(provider);
            LocalNotificationTemplate template = CreateTemplate(
                "energy_full",
                "Energy Full",
                "Your energy is ready.");
            var reference = new LocalNotificationReference(template);
            var localizedContent = new LocalNotificationContent(
                "Năng lượng đã đầy",
                "Bạn có thể tiếp tục chơi.");

            LocalNotificationOperationResult scheduled =
                await service.ScheduleAsync(
                    reference,
                    localizedContent,
                    LocalNotificationSchedule.After(
                        TimeSpan.FromMinutes(1)),
                    "slot_a");
            LocalNotificationOperationResult cancelled =
                await service.CancelAsync(reference);

            Assert.That(scheduled.Success, Is.True);
            Assert.That(cancelled.Success, Is.True);
            Assert.That(provider.Scheduled, Has.Count.EqualTo(1));
            Assert.That(
                provider.Scheduled[0].Notification.Id,
                Is.EqualTo("energy_full"));
            Assert.That(
                provider.Scheduled[0].Notification.Title,
                Is.EqualTo("Năng lượng đã đầy"));
            Assert.That(
                provider.Scheduled[0].Notification.Payload,
                Is.EqualTo("slot_a"));
            Assert.That(provider.Cancelled, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Initialize_DoesNotRequestPermission()
        {
            var provider = new RecordingNotificationProvider();
            ILocalNotificationService service = CreateService(provider);

            await service.InitializeAsync();

            Assert.That(provider.InitializeCount, Is.EqualTo(1));
            Assert.That(provider.RequestAuthorizationCount, Is.Zero);
            Assert.That(
                service.Current.Authorization,
                Is.EqualTo(
                    LocalNotificationAuthorizationStatus.NotDetermined));
        }

        [Test]
        public async Task RequestAuthorization_PublishesRequestingBeforeResult()
        {
            var provider = new RecordingNotificationProvider();
            provider.AuthorizationCompletion =
                new TaskCompletionSource<
                    LocalNotificationAuthorizationStatus>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            ILocalNotificationService service = CreateService(provider);
            var observed =
                new List<LocalNotificationAuthorizationStatus>();
            service.Changed += snapshot =>
                observed.Add(snapshot.Authorization);

            Task<LocalNotificationAuthorizationStatus> request =
                service.RequestAuthorizationAsync();
            await WaitUntilAsync(
                () => provider.RequestAuthorizationCount == 1);

            Assert.That(
                observed,
                Does.Contain(
                    LocalNotificationAuthorizationStatus.Requesting));

            provider.AuthorizationCompletion.SetResult(
                LocalNotificationAuthorizationStatus.Granted);
            LocalNotificationAuthorizationStatus result = await request;

            Assert.That(
                result,
                Is.EqualTo(LocalNotificationAuthorizationStatus.Granted));
            Assert.That(
                service.Current.Authorization,
                Is.EqualTo(LocalNotificationAuthorizationStatus.Granted));
        }

        [Test]
        public async Task RefreshAuthorization_UpdatesSnapshot()
        {
            var provider = new RecordingNotificationProvider();
            ILocalNotificationService service = CreateService(provider);
            await service.InitializeAsync();
            provider.Authorization =
                LocalNotificationAuthorizationStatus.Granted;

            LocalNotificationAuthorizationStatus result =
                await service.RefreshAuthorizationAsync();

            Assert.That(
                result,
                Is.EqualTo(LocalNotificationAuthorizationStatus.Granted));
            Assert.That(
                service.Current.Authorization,
                Is.EqualTo(LocalNotificationAuthorizationStatus.Granted));
            Assert.That(provider.RefreshAuthorizationCount, Is.EqualTo(2));
        }

        [Test]
        public async Task Schedule_SameLogicalIdReusesNativeId()
        {
            var provider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService service = CreateService(provider);
            LocalNotificationRequest first = Request(
                "energy_ready",
                "Energy ready");
            LocalNotificationRequest updated = Request(
                "energy_ready",
                "Energy full");

            LocalNotificationOperationResult firstResult =
                await service.ScheduleAsync(first);
            LocalNotificationOperationResult secondResult =
                await service.ScheduleAsync(updated);

            Assert.That(firstResult.Success, Is.True);
            Assert.That(secondResult.Success, Is.True);
            Assert.That(provider.Scheduled, Has.Count.EqualTo(2));
            Assert.That(
                provider.Scheduled[1].NativeId,
                Is.EqualTo(provider.Scheduled[0].NativeId));
            Assert.That(service.Current.OwnedNotificationCount, Is.EqualTo(1));
        }

        [Test]
        public async Task CancelAll_CancelsOnlyOwnedNativeIds()
        {
            var provider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService service = CreateService(provider);
            await service.ScheduleAsync(Request("energy", "Energy"));
            await service.ScheduleAsync(Request("chest", "Chest"));
            int[] ownedIds = provider.Scheduled
                .Select(entry => entry.NativeId)
                .OrderBy(id => id)
                .ToArray();

            LocalNotificationOperationResult result =
                await service.CancelAllOwnedAsync();

            Assert.That(result.Success, Is.True);
            Assert.That(
                provider.Cancelled.OrderBy(id => id).ToArray(),
                Is.EqualTo(ownedIds));
            Assert.That(service.Current.OwnedNotificationCount, Is.Zero);
        }

        [Test]
        public async Task Opened_OneTimeRemovesOwnershipAndPublishesPayload()
        {
            var provider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService service = CreateService(provider);
            LocalNotificationOpened opened = null;
            service.Opened += value => opened = value;
            await service.ScheduleAsync(
                Request("daily_reward", "Reward", "reward_payload"));

            provider.RaiseOpened(
                provider.Scheduled[0].NativeId,
                "reward_payload");
            await WaitUntilAsync(
                () => service.Current.OwnedNotificationCount == 0);

            Assert.That(opened, Is.Not.Null);
            Assert.That(opened.Id, Is.EqualTo("daily_reward"));
            Assert.That(opened.Payload, Is.EqualTo("reward_payload"));
        }

        [Test]
        public async Task Opened_DailyScheduleRetainsOwnership()
        {
            var provider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService service = CreateService(provider);
            var request = new LocalNotificationRequest(
                "daily_reward",
                "Reward",
                "Reward ready",
                LocalNotificationSchedule.Daily(9, 0));
            await service.ScheduleAsync(request);
            LocalNotificationOpened opened = null;
            service.Opened += value => opened = value;

            provider.RaiseOpened(provider.Scheduled[0].NativeId, string.Empty);
            await WaitUntilAsync(() => opened != null);

            Assert.That(service.Current.OwnedNotificationCount, Is.EqualTo(1));
        }

        private ILocalNotificationService CreateService(
            RecordingNotificationProvider provider)
        {
            Type serviceType = typeof(LocalNotificationModule)
                .Assembly
                .GetType(
                    "UnityArchitect.Systems.LocalNotifications." +
                    "LocalNotificationService",
                    true);
            var service = (ILocalNotificationService)Activator.CreateInstance(
                serviceType,
                provider,
                new InMemorySaveService(),
                "local_notification_tests");
            _disposables.Add((IDisposable)service);
            return service;
        }

        private LocalNotificationTemplate CreateTemplate(
            string id,
            string title,
            string body)
        {
            LocalNotificationTemplate template =
                ScriptableObject.CreateInstance<LocalNotificationTemplate>();
            _unityObjects.Add(template);
            var serialized = new SerializedObject(template);
            serialized.FindProperty("notificationId").stringValue = id;
            serialized.FindProperty("defaultTitle").stringValue = title;
            serialized.FindProperty("defaultBody").stringValue = body;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return template;
        }

        private static void SetSchedule(
            LocalNotificationTemplate template,
            LocalNotificationSchedulePresetKind kind,
            Action<SerializedProperty> configure)
        {
            var serialized = new SerializedObject(template);
            SerializedProperty schedule =
                serialized.FindProperty("defaultSchedule");
            schedule.FindPropertyRelative("kind").enumValueIndex = (int)kind;
            configure?.Invoke(schedule);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static LocalNotificationRequest Request(
            string id,
            string title,
            string payload = "")
        {
            return new LocalNotificationRequest(
                id,
                title,
                "Notification body",
                LocalNotificationSchedule.After(TimeSpan.FromMinutes(1)),
                payload);
        }

        private static async Task WaitUntilAsync(Func<bool> condition)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(2);

            while (!condition())
            {
                if (DateTime.UtcNow >= deadline)
                {
                    Assert.Fail("Timed out waiting for notification state.");
                }

                await Task.Delay(10);
            }
        }
    }

    internal sealed class RecordingNotificationProvider :
        ILocalNotificationProvider
    {
        public bool IsSupported { get; set; } = true;
        public LocalNotificationAuthorizationStatus Authorization { get; set; } =
            LocalNotificationAuthorizationStatus.NotDetermined;
        public int InitializeCount { get; private set; }
        public int RefreshAuthorizationCount { get; private set; }
        public int RequestAuthorizationCount { get; private set; }
        public List<LocalNotificationProviderRequest> Scheduled { get; } =
            new List<LocalNotificationProviderRequest>();
        public List<int> Cancelled { get; } = new List<int>();
        public TaskCompletionSource<LocalNotificationAuthorizationStatus>
            AuthorizationCompletion { get; set; }

        public event Action<LocalNotificationProviderOpened> Opened;

        public Task InitializeAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            InitializeCount++;
            return Task.CompletedTask;
        }

        public Task<LocalNotificationAuthorizationStatus>
            RefreshAuthorizationAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RefreshAuthorizationCount++;
            return Task.FromResult(Authorization);
        }

        public async Task<LocalNotificationAuthorizationStatus>
            RequestAuthorizationAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequestAuthorizationCount++;

            if (AuthorizationCompletion != null)
            {
                Authorization = await AuthorizationCompletion.Task;
            }
            else
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted;
            }

            return Authorization;
        }

        public Task ScheduleAsync(
            LocalNotificationProviderRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Scheduled.Add(request);
            return Task.CompletedTask;
        }

        public Task CancelAsync(
            int nativeId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Cancelled.Add(nativeId);
            return Task.CompletedTask;
        }

        public Task ClearBadgeAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task OpenSettingsAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public void RaiseOpened(int nativeId, string payload)
        {
            Opened?.Invoke(
                new LocalNotificationProviderOpened(nativeId, payload));
        }
    }

    internal sealed class InMemorySaveService : ISaveService
    {
        private readonly Dictionary<string, object> _values =
            new Dictionary<string, object>(StringComparer.Ordinal);

        public Task SaveAsync<TValue>(
            string key,
            TValue value,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values[key] = value;
            return Task.CompletedTask;
        }

        public Task<TValue> LoadAsync<TValue>(
            string key,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult((TValue)_values[key]);
        }

        public Task<SaveLoadResult<TValue>> TryLoadAsync<TValue>(
            string key,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(
                _values.TryGetValue(key, out object value)
                    ? SaveLoadResult<TValue>.Succeeded((TValue)value)
                    : SaveLoadResult<TValue>.NotFound());
        }

        public Task<bool> ExistsAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_values.ContainsKey(key));
        }

        public Task DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values.Remove(key);
            return Task.CompletedTask;
        }

        public Task DeleteAllAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values.Clear();
            return Task.CompletedTask;
        }
    }
}
