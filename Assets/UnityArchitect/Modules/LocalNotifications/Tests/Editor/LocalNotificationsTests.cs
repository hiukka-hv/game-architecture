using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityEngine;
using UnityArchitect.Platforms.Unity.LocalNotifications;
using UnityArchitect.Platforms.Unity.LocalNotifications.Editor;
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
        public void TemplateAssignment_WhenCurrent_AssignsAndSupportsUndo()
        {
            TemplateOwner owner = ScriptableObject.CreateInstance<TemplateOwner>();
            _unityObjects.Add(owner);
            LocalNotificationTemplate template = CreateTemplate("test", "Title", "Body");
            EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(owner);
            Assert.That(LocalNotificationTemplateAssetUtility.CanAssignCurrent(
                owner, "template", snapshot), Is.True);
            Assert.That(LocalNotificationTemplateAssetUtility.TryAssignCreatedTemplate(
                owner, "template", template, snapshot), Is.True);
            using (SerializedObject serialized = new SerializedObject(owner))
            {
                Assert.That(serialized.FindProperty("template").objectReferenceValue, Is.SameAs(template));
            }
            Assert.That(owner.Template, Is.SameAs(template));
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            using (SerializedObject serialized = new SerializedObject(owner))
            {
                Assert.That(serialized.FindProperty("template").objectReferenceValue, Is.Null);
            }
            Undo.ClearUndo(owner);
        }

        [Test]
        public void TemplateAssignment_WhenTargetChanges_PreservesReplacementAndCreatedTemplate()
        {
            TemplateOwner owner = ScriptableObject.CreateInstance<TemplateOwner>();
            _unityObjects.Add(owner);
            LocalNotificationTemplate created = CreateTemplate("created", "Title", "Body");
            LocalNotificationTemplate replacement = CreateTemplate("replacement", "Title", "Body");
            EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(owner);
            using (SerializedObject serialized = new SerializedObject(owner))
            {
                serialized.FindProperty("template").objectReferenceValue = replacement;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            Assert.That(LocalNotificationTemplateAssetUtility.TryAssignCreatedTemplate(
                owner, "template", created, snapshot), Is.False);
            using (SerializedObject serialized = new SerializedObject(owner))
            {
                Assert.That(serialized.FindProperty("template").objectReferenceValue, Is.SameAs(replacement));
            }
            Assert.That(created != null, Is.True);
            Assert.That(LocalNotificationTemplateAssetUtility.CanAssignCurrent(
                owner, "missing", new EditorUiSelectionSnapshot(owner)), Is.False);
            UnityEngine.Object.DestroyImmediate(owner);
            _unityObjects.Remove(owner);
            Assert.That(LocalNotificationTemplateAssetUtility.TryAssignCreatedTemplate(
                owner, "template", created, snapshot), Is.False);
        }

        private sealed class TemplateOwner : ScriptableObject
        {
            [SerializeField] private LocalNotificationTemplate template = null;

            public LocalNotificationTemplate Template => template;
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
        public async Task Schedule_WhenImmediateRequested_UsesSafeInterval()
        {
            var provider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService service = CreateService(provider);
            LocalNotificationSchedule schedule =
                LocalNotificationSchedule.Immediate();
            var request = new LocalNotificationRequest(
                "welcome_back",
                "Welcome Back",
                "Your game is ready.",
                schedule);

            LocalNotificationOperationResult result =
                await service.ScheduleAsync(request);

            Assert.That(result.Success, Is.True);
            Assert.That(
                schedule.Kind,
                Is.EqualTo(LocalNotificationScheduleKind.Immediate));
            Assert.That(schedule.Delay, Is.EqualTo(TimeSpan.FromSeconds(1)));
            Assert.That(provider.Scheduled, Has.Count.EqualTo(1));
            Assert.That(
                provider.Scheduled[0].Notification.Schedule.Kind,
                Is.EqualTo(LocalNotificationScheduleKind.Immediate));
        }

        [Test]
        public void ScheduleKind_PreservesSerializedNumericValues()
        {
            Assert.That((int)LocalNotificationScheduleKind.Delay, Is.Zero);
            Assert.That((int)LocalNotificationScheduleKind.DateTime, Is.EqualTo(1));
            Assert.That(
                (int)LocalNotificationScheduleKind.DailyLocalTime,
                Is.EqualTo(2));
            Assert.That(
                (int)LocalNotificationScheduleKind.Immediate,
                Is.EqualTo(3));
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
        public void ScheduleDrawer_InvalidCalendarDateUsesResponsiveErrorHeight()
        {
            LocalNotificationTemplate template = CreateTemplate(
                "event_start",
                "Event Start",
                "The event is ready.");
            var serialized = new SerializedObject(template);
            SerializedProperty schedule =
                serialized.FindProperty("defaultSchedule");
            schedule.FindPropertyRelative("kind").enumValueIndex =
                (int)LocalNotificationSchedulePresetKind.Scheduled;
            schedule.FindPropertyRelative("scheduledYear").intValue = 2025;
            schedule.FindPropertyRelative("scheduledMonth").intValue = 2;
            schedule.FindPropertyRelative("scheduledDay").intValue = 31;
            schedule.FindPropertyRelative("scheduledHour").intValue = 10;
            schedule.FindPropertyRelative("scheduledMinute").intValue = 30;

            float[] widths = { 240f, 280f, 320f, 480f, 680f, 780f };
            for (int index = 0; index < widths.Length; index++)
            {
                float height = GetScheduleDrawerHeight(schedule, widths[index]);
                Assert.That(float.IsNaN(height), Is.False);
                Assert.That(float.IsInfinity(height), Is.False);
                Assert.That(height, Is.GreaterThan(0f));
            }

            float invalidHeight = GetScheduleDrawerHeight(schedule, 480f);
            schedule.FindPropertyRelative("scheduledDay").intValue = 28;
            float validHeight = GetScheduleDrawerHeight(schedule, 480f);
            Assert.That(invalidHeight, Is.GreaterThan(validHeight));
        }

        [Test]
        public void Manager_SynchronizesSelectionFromNotificationList()
        {
            LocalNotificationTemplate previous = CreateTemplate(
                "previous_notification",
                "Previous",
                "Previous body");
            LocalNotificationTemplate selected = CreateTemplate(
                "selected_notification",
                "Selected",
                "Selected body");
            LocalNotificationsManagerWindow window =
                ScriptableObject.CreateInstance<
                    LocalNotificationsManagerWindow>();
            _unityObjects.Add(window);

            FieldInfo listField = typeof(LocalNotificationsManagerWindow)
                .GetField(
                    "_notificationListGUI",
                    BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo selectedField = typeof(LocalNotificationsManagerWindow)
                .GetField(
                    "_selectedTemplate",
                    BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo synchronize = typeof(LocalNotificationsManagerWindow)
                .GetMethod(
                    "SynchronizeSelectedTemplate",
                    BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(listField, Is.Not.Null);
            Assert.That(selectedField, Is.Not.Null);
            Assert.That(synchronize, Is.Not.Null);

            object list = listField.GetValue(window);
            MethodInfo select = list.GetType().GetMethod(
                "Select",
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(select, Is.Not.Null);

            selectedField.SetValue(window, previous);
            select.Invoke(list, new object[] { selected, false });
            synchronize.Invoke(window, null);

            Assert.That(selectedField.GetValue(window), Is.SameAs(selected));
        }

        [Test]
        public void NotificationList_ExpandingAnotherRowKeepsOneDetailOwner()
        {
            LocalNotificationTemplate first = CreateTemplate(
                "first_notification",
                "First",
                "First body");
            LocalNotificationTemplate second = CreateTemplate(
                "second_notification",
                "Second",
                "Second body");
            LocalNotificationsManagerWindow window =
                ScriptableObject.CreateInstance<
                    LocalNotificationsManagerWindow>();
            _unityObjects.Add(window);
            FieldInfo listField = typeof(LocalNotificationsManagerWindow)
                .GetField(
                    "_notificationListGUI",
                    BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(listField, Is.Not.Null);

            object list = listField.GetValue(window);
            Type listType = list.GetType();
            MethodInfo select = listType.GetMethod(
                "Select",
                BindingFlags.Instance | BindingFlags.Public);
            PropertyInfo selectedTemplate = listType.GetProperty(
                "SelectedTemplate",
                BindingFlags.Instance | BindingFlags.Public);
            FieldInfo expandedField = listType.GetField(
                "_expandedTemplateId",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(select, Is.Not.Null);
            Assert.That(selectedTemplate, Is.Not.Null);
            Assert.That(expandedField, Is.Not.Null);

            select.Invoke(list, new object[] { first, true });
            select.Invoke(list, new object[] { second, true });

            Assert.That(
                expandedField.GetValue(list),
                Is.EqualTo(second.GetInstanceID()));
            Assert.That(selectedTemplate.GetValue(list), Is.SameAs(second));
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
        public async Task Schedule_WhenRegistrySaveFails_RollsBackOwnership()
        {
            var provider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            var save = new InMemorySaveService
            {
                FailNextSave = true
            };
            ILocalNotificationService service = CreateService(provider, save);

            LocalNotificationOperationResult failed =
                await service.ScheduleAsync(Request("energy", "Energy"));
            LocalNotificationOperationResult retried =
                await service.ScheduleAsync(Request("energy", "Energy"));

            Assert.That(
                failed.Status,
                Is.EqualTo(LocalNotificationOperationStatus.Failed));
            Assert.That(retried.Success, Is.True);
            Assert.That(provider.Scheduled, Has.Count.EqualTo(1));
            Assert.That(service.Current.OwnedNotificationCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Schedule_WhenMetadataSaveFails_RestoresPreviousGroup()
        {
            var provider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            var save = new InMemorySaveService();
            ILocalNotificationService service = CreateService(provider, save);
            await service.ScheduleAsync(
                Request("energy", "Energy", group: "engagement"));
            save.FailNextSave = true;
            var updated = new LocalNotificationRequest(
                "energy",
                "Energy",
                "Notification body",
                LocalNotificationSchedule.Daily(9, 0),
                group: "daily");

            LocalNotificationOperationResult failed =
                await service.ScheduleAsync(updated);
            LocalNotificationOperationResult cancelled =
                await service.CancelGroupAsync("engagement");

            Assert.That(
                failed.Status,
                Is.EqualTo(LocalNotificationOperationStatus.Failed));
            Assert.That(cancelled.Success, Is.True);
            Assert.That(provider.Scheduled, Has.Count.EqualTo(1));
            Assert.That(service.Current.OwnedNotificationCount, Is.Zero);
        }

        [Test]
        public async Task IsOwned_AfterRestart_UsesExactPersistedId()
        {
            var save = new InMemorySaveService();
            var firstProvider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService firstService =
                CreateService(firstProvider, save);
            await firstService.ScheduleAsync(Request("energy", "Energy"));
            ((IDisposable)firstService).Dispose();

            var restartedProvider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService restartedService =
                CreateService(restartedProvider, save);

            bool ownsEnergy =
                await restartedService.IsOwnedAsync("energy");
            bool ownsChest =
                await restartedService.IsOwnedAsync("chest");

            Assert.That(ownsEnergy, Is.True);
            Assert.That(ownsChest, Is.False);
            Assert.That(
                restartedProvider.RequestAuthorizationCount,
                Is.Zero);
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
        public async Task CancelGroup_CancelsOnlyMatchingOwnedIds()
        {
            var provider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService service = CreateService(provider);
            await service.ScheduleAsync(
                Request("energy", "Energy", group: "engagement"));
            await service.ScheduleAsync(
                Request("chest", "Chest", group: "engagement"));
            await service.ScheduleAsync(
                Request("daily", "Daily", group: "rewards"));
            int[] engagementIds = provider.Scheduled
                .Where(entry =>
                    entry.Notification.Group == "engagement")
                .Select(entry => entry.NativeId)
                .OrderBy(id => id)
                .ToArray();

            LocalNotificationOperationResult result =
                await service.CancelGroupAsync("engagement");

            Assert.That(result.Success, Is.True);
            Assert.That(
                provider.Cancelled.OrderBy(id => id).ToArray(),
                Is.EqualTo(engagementIds));
            Assert.That(service.Current.OwnedNotificationCount, Is.EqualTo(1));
        }

        [Test]
        public void CancelGroup_WhenGroupInvalid_RejectsBeforeInitialization()
        {
            var provider = new RecordingNotificationProvider();
            ILocalNotificationService service = CreateService(provider);

            Assert.ThrowsAsync<ArgumentException>(
                () => service.CancelGroupAsync("daily rewards"));

            Assert.That(provider.InitializeCount, Is.Zero);
            Assert.That(provider.Cancelled, Is.Empty);
        }

        [Test]
        public async Task CancelGroup_AfterRestart_UsesPersistedOwnership()
        {
            var save = new InMemorySaveService();
            var firstProvider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService firstService =
                CreateService(firstProvider, save);
            await firstService.ScheduleAsync(
                Request("energy", "Energy", group: "engagement"));
            await firstService.ScheduleAsync(
                Request("chest", "Chest", group: "engagement"));
            int[] persistedIds = firstProvider.Scheduled
                .Select(entry => entry.NativeId)
                .OrderBy(id => id)
                .ToArray();
            ((IDisposable)firstService).Dispose();

            var restartedProvider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService restartedService =
                CreateService(restartedProvider, save);

            LocalNotificationOperationResult result =
                await restartedService.CancelGroupAsync("engagement");

            Assert.That(result.Success, Is.True);
            Assert.That(
                restartedProvider.Cancelled.OrderBy(id => id).ToArray(),
                Is.EqualTo(persistedIds));
            Assert.That(
                restartedService.Current.OwnedNotificationCount,
                Is.Zero);
        }

        [Test]
        public async Task Initialize_WithLegacyUngroupedEntry_LoadsRegistry()
        {
            var save = new InMemorySaveService();
            var firstProvider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService firstService =
                CreateService(firstProvider, save);
            await firstService.ScheduleAsync(Request("energy", "Energy"));
            save.RemovePersistedGroups("local_notification_tests");
            ((IDisposable)firstService).Dispose();

            var restartedProvider = new RecordingNotificationProvider
            {
                Authorization =
                    LocalNotificationAuthorizationStatus.Granted
            };
            ILocalNotificationService restartedService =
                CreateService(restartedProvider, save);

            await restartedService.InitializeAsync();
            LocalNotificationOperationResult result =
                await restartedService.CancelAsync("energy");

            Assert.That(result.Success, Is.True);
            Assert.That(
                restartedService.Current.OwnedNotificationCount,
                Is.Zero);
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
            RecordingNotificationProvider provider,
            ISaveService save = null)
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
                save ?? new InMemorySaveService(),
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

        private static float GetScheduleDrawerHeight(
            SerializedProperty property,
            float width)
        {
            MethodInfo method = typeof(LocalNotificationSchedulePresetDrawer)
                .GetMethod(
                    "GetHeightForWidth",
                    BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return (float)method.Invoke(
                null,
                new object[] { property, width });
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
            string payload = "",
            string group = "")
        {
            return new LocalNotificationRequest(
                id,
                title,
                "Notification body",
                LocalNotificationSchedule.After(TimeSpan.FromMinutes(1)),
                payload,
                group: group);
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

        public bool FailNextSave { get; set; }

        public Task SaveAsync<TValue>(
            string key,
            TValue value,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (FailNextSave)
            {
                FailNextSave = false;
                throw new InvalidOperationException(
                    "Simulated notification registry save failure.");
            }

            _values[key] = value;
            return Task.CompletedTask;
        }

        public void RemovePersistedGroups(string key)
        {
            object registry = _values[key];
            object entries = registry
                .GetType()
                .GetField("entries")
                ?.GetValue(registry);

            foreach (object entry in (System.Collections.IEnumerable)entries)
            {
                entry.GetType().GetField("group")?.SetValue(entry, null);
            }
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
