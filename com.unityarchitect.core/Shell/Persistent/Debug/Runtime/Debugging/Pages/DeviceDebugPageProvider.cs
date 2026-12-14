using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.LocalNotifications;

namespace Game.Debugging
{
    internal sealed class DeviceDebugPageProvider : IDebugPageProvider
    {
        private const string TestNotificationId = "debug.device.test";
        private readonly DebugServiceAccessor _services;
        private string _lastHapticResult = "Not tested";
        private string _lastNotificationResult = "No operation";

        public string Id => "device";
        public string DisplayName => "Device";
        public int Order => 20;

        public DeviceDebugPageProvider(
            DebugServiceAccessor services)
        {
            _services = services
                ?? throw new ArgumentNullException(nameof(services));
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Haptics")
                .Value("Available", GetHapticsAvailability)
                .Value("Last Result", () => _lastHapticResult)
                .Button("Test Haptic", TestHapticAsync)
                .Header("Local Notifications")
                .Value("State", GetNotificationState)
                .Value("Authorization", GetNotificationAuthorization)
                .Value("Owned", GetOwnedNotificationCount)
                .Value("Last Operation", () => _lastNotificationResult)
                .Button("Initialize", InitializeNotificationsAsync)
                .Button("Request Permission", RequestPermissionAsync)
                .Button("Schedule Test (10s)", ScheduleTestNotificationAsync)
                .Button("Cancel Test", CancelTestNotificationAsync)
                .Build();
        }

        private IHapticsService HapticsOrNull() =>
            _services.TryGetShared<IHapticsService>();

        private ILocalNotificationService NotificationsOrNull() =>
            _services.TryGetShared<ILocalNotificationService>();

        private ILocalNotificationService Notifications() =>
            _services.GetShared<ILocalNotificationService>();

        private string GetHapticsAvailability()
        {
            IHapticsService haptics = HapticsOrNull();
            return haptics == null
                ? "Unavailable"
                : $"{haptics.Capabilities} / " +
                  (haptics.IsEnabled ? "Enabled" : "Disabled");
        }

        private string GetNotificationState()
        {
            ILocalNotificationService notifications =
                NotificationsOrNull();
            if (notifications == null)
            {
                return "Unavailable";
            }

            LocalNotificationServiceSnapshot snapshot =
                notifications.Current;
            if (snapshot.State ==
                LocalNotificationServiceState.Uninitialized)
            {
                return snapshot.State.ToString();
            }

            return snapshot.IsSupported
                ? snapshot.State.ToString()
                : $"{snapshot.State} / Unsupported";
        }

        private string GetNotificationAuthorization()
        {
            return NotificationsOrNull()?.Current.Authorization.ToString()
                   ?? "Unavailable";
        }

        private string GetOwnedNotificationCount()
        {
            return NotificationsOrNull()?.Current.OwnedNotificationCount
                       .ToString()
                   ?? "Unavailable";
        }

        private Task TestHapticAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            IHapticsService haptics = HapticsOrNull();
            _lastHapticResult = haptics == null
                ? "Unavailable"
                : haptics.TryPlay(HapticPattern.Selection)
                    .ToString();
            return Task.CompletedTask;
        }

        private async Task InitializeNotificationsAsync(
            CancellationToken token)
        {
            await Notifications().InitializeAsync(token);
            _lastNotificationResult =
                $"Initialized: {Notifications().Current.State}";
        }

        private async Task RequestPermissionAsync(
            CancellationToken token)
        {
            LocalNotificationAuthorizationStatus status =
                await Notifications().RequestAuthorizationAsync(token);
            _lastNotificationResult = $"Permission: {status}";
        }

        private async Task ScheduleTestNotificationAsync(
            CancellationToken token)
        {
            var request = new LocalNotificationRequest(
                TestNotificationId,
                "Unity Architect",
                "Local notification test completed.",
                LocalNotificationSchedule.After(TimeSpan.FromSeconds(10)),
                payload: TestNotificationId,
                showInForeground: true);

            LocalNotificationOperationResult result =
                await Notifications().ScheduleAsync(request, token);
            _lastNotificationResult = Format(result);
        }

        private async Task CancelTestNotificationAsync(
            CancellationToken token)
        {
            LocalNotificationOperationResult result =
                await Notifications().CancelAsync(
                    TestNotificationId,
                    token);
            _lastNotificationResult = Format(result);
        }

        private static string Format(
            LocalNotificationOperationResult result)
        {
            if (result == null)
            {
                return "No result";
            }

            return string.IsNullOrWhiteSpace(result.Error)
                ? result.Status.ToString()
                : $"{result.Status}: {result.Error}";
        }
    }
}
