using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Firebase.RemoteConfig;
using UnityArchitect.Systems.RemoteConfig;
using FirebaseRuntimeHost =
    UnityArchitect.Platforms.Unity.Firebase.FirebaseRuntime;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Firebase
{
    /// <summary>
    /// Adapts Firebase provider keys and values to the provider-neutral Remote
    /// Config source contract. Logical-key mapping remains in the base module.
    /// </summary>
    internal sealed class FirebaseRemoteConfigSource :
        IRemoteConfigSource
    {
        private readonly IReadOnlyDictionary<string, RemoteConfigValue>
            _defaults;
        private readonly TimeSpan _minimumFetchInterval;
        private readonly TimeSpan _fetchTimeout;

        public FirebaseRemoteConfigSource(
            IReadOnlyDictionary<string, RemoteConfigValue> defaults,
            TimeSpan minimumFetchInterval,
            TimeSpan fetchTimeout)
        {
            _defaults = defaults ??
                throw new ArgumentNullException(nameof(defaults));

            if (minimumFetchInterval < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(minimumFetchInterval));
            }

            if (fetchTimeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(fetchTimeout));
            }

            _minimumFetchInterval = minimumFetchInterval;
            _fetchTimeout = fetchTimeout;
        }

        public async Task<RemoteConfigPayload> FetchAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await FirebaseRuntimeHost.InitializeAsync(cancellationToken)
                .ConfigureAwait(false);
            await UniTask.SwitchToMainThread(cancellationToken);

            FirebaseRemoteConfig remoteConfig =
                FirebaseRemoteConfig.DefaultInstance;
            var settings = new ConfigSettings
            {
                FetchTimeoutInMilliseconds = ToMilliseconds(_fetchTimeout),
                MinimumFetchIntervalInMilliseconds =
                    ToMilliseconds(_minimumFetchInterval)
            };

            await WaitForCallerAsync(
                    remoteConfig.SetConfigSettingsAsync(settings),
                    cancellationToken);
            await UniTask.SwitchToMainThread(cancellationToken);
            await WaitForCallerAsync(
                    remoteConfig.SetDefaultsAsync(CreateFirebaseDefaults()),
                    cancellationToken);
            await UniTask.SwitchToMainThread(cancellationToken);
            await WaitForCallerAsync(
                    remoteConfig.FetchAndActivateAsync(),
                    cancellationToken);

            await UniTask.SwitchToMainThread(cancellationToken);
            ConfigInfo info = remoteConfig.Info;

            if (info.LastFetchStatus != LastFetchStatus.Success)
            {
                throw new InvalidOperationException(
                    "Firebase Remote Config fetch did not succeed. " +
                    $"Status: {info.LastFetchStatus}; reason: " +
                    $"{info.LastFetchFailureReason}.");
            }

            var values = new Dictionary<string, RemoteConfigValue>(
                _defaults.Count,
                StringComparer.Ordinal);

            foreach (KeyValuePair<string, RemoteConfigValue> pair
                     in _defaults)
            {
                try
                {
                    values.Add(
                        pair.Key,
                        ReadValue(
                            remoteConfig.GetValue(pair.Key),
                            pair.Value.Type));
                }
                catch (Exception exception)
                    when (!(exception is OperationCanceledException))
                {
                    throw new InvalidOperationException(
                        $"Firebase Remote Config key '{pair.Key}' could " +
                        $"not be converted to {pair.Value.Type}.",
                        exception);
                }
            }

            DateTime fetchTime = info.FetchTime;
            DateTimeOffset fetchedAtUtc = fetchTime == default
                ? DateTimeOffset.UtcNow
                : new DateTimeOffset(fetchTime.ToUniversalTime());

            return new RemoteConfigPayload(values, fetchedAtUtc);
        }

        private Dictionary<string, object> CreateFirebaseDefaults()
        {
            var values = new Dictionary<string, object>(
                _defaults.Count,
                StringComparer.Ordinal);

            foreach (KeyValuePair<string, RemoteConfigValue> pair
                     in _defaults)
            {
                values.Add(pair.Key, ToFirebaseValue(pair.Value));
            }

            return values;
        }

        private static object ToFirebaseValue(RemoteConfigValue value)
        {
            switch (value.Type)
            {
                case RemoteConfigValueType.String:
                    value.TryGetString(out string stringValue);
                    return stringValue;
                case RemoteConfigValueType.Boolean:
                    value.TryGetBoolean(out bool booleanValue);
                    return booleanValue;
                case RemoteConfigValueType.Integer:
                    value.TryGetInteger(out long integerValue);
                    return integerValue;
                case RemoteConfigValueType.Number:
                    value.TryGetNumber(out double numberValue);
                    return numberValue;
                case RemoteConfigValueType.Json:
                    value.TryGetJson(out string jsonValue);
                    return jsonValue;
                default:
                    throw new InvalidOperationException(
                        $"Unsupported Remote Config value type " +
                        $"'{value.Type}'.");
            }
        }

        private static RemoteConfigValue ReadValue(
            ConfigValue value,
            RemoteConfigValueType expectedType)
        {
            switch (expectedType)
            {
                case RemoteConfigValueType.String:
                    return RemoteConfigValue.FromString(value.StringValue);
                case RemoteConfigValueType.Boolean:
                    return RemoteConfigValue.FromBoolean(value.BooleanValue);
                case RemoteConfigValueType.Integer:
                    return RemoteConfigValue.FromInteger(value.LongValue);
                case RemoteConfigValueType.Number:
                    return RemoteConfigValue.FromNumber(value.DoubleValue);
                case RemoteConfigValueType.Json:
                    return RemoteConfigValue.FromJson(value.StringValue);
                default:
                    throw new InvalidOperationException(
                        $"Unsupported Remote Config value type " +
                        $"'{expectedType}'.");
            }
        }

        private static ulong ToMilliseconds(TimeSpan value)
        {
            double milliseconds = value.TotalMilliseconds;
            if (milliseconds < 0d || milliseconds > ulong.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            return checked((ulong)Math.Round(milliseconds));
        }

        private static async Task WaitForCallerAsync(
            Task operation,
            CancellationToken cancellationToken)
        {
            if (operation == null)
            {
                throw new ArgumentNullException(nameof(operation));
            }

            if (!cancellationToken.CanBeCanceled || operation.IsCompleted)
            {
                await operation.ConfigureAwait(false);
                return;
            }

            var cancellation = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                if (operation != await Task.WhenAny(
                        operation,
                        cancellation.Task)
                    .ConfigureAwait(false))
                {
                    ObserveFault(operation);
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await operation.ConfigureAwait(false);
        }

        private static void ObserveFault(Task operation)
        {
            _ = operation.ContinueWith(
                completed =>
                {
                    _ = completed.Exception;
                },
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted |
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }
}
