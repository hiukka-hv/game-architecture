using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.FeatureFlags;

namespace Game.Debugging
{
    internal sealed class FeatureFlagsDebugPageProvider :
        IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private string _key = "debug.feature";

        public string Id => "feature-flags";
        public string DisplayName => "Feature Flags";
        public int Order => 22;

        public FeatureFlagsDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Registry")
                .Value("Summary", GetSummary)
                .Value("Known Keys", GetKnownKeys)
                .Button("Clear All Remote Values", ClearRemoteAsync, true)
                .Button("Clear All Overrides", ClearOverridesAsync, true)
                .Header("Selected Flag")
                .TextField(
                    "Key",
                    () => _key,
                    value => _key = value.Trim(),
                    "debug.feature")
                .Value("State", GetSelectedState)
                .Button("Set Default OFF", token => SetDefaultAsync(false, token))
                .Button("Set Default ON", token => SetDefaultAsync(true, token))
                .Button("Set Remote OFF", token => SetRemoteAsync(false, token))
                .Button("Set Remote ON", token => SetRemoteAsync(true, token))
                .Button("Clear Remote Value", token => SetRemoteAsync(null, token))
                .Button("Set Override OFF", token => SetOverrideAsync(false, token))
                .Button("Set Override ON", token => SetOverrideAsync(true, token))
                .Button(
                    "Clear Override",
                    token => SetOverrideAsync(null, token))
                .Build();
        }

        private string GetSummary()
        {
            IReadOnlyList<FeatureFlagSnapshot> flags =
                GetFlags().GetAll();
            int enabled = 0;
            int remote = 0;
            int overrides = 0;

            for (int index = 0; index < flags.Count; index++)
            {
                FeatureFlagSnapshot flag = flags[index];
                if (flag.IsEnabled)
                {
                    enabled++;
                }

                if (flag.RemoteValue.HasValue)
                {
                    remote++;
                }

                if (flag.OverrideValue.HasValue)
                {
                    overrides++;
                }
            }

            return $"{flags.Count} known · {enabled} enabled · " +
                   $"{remote} remote · {overrides} overridden";
        }

        private string GetKnownKeys()
        {
            IReadOnlyList<FeatureFlagSnapshot> flags =
                GetFlags().GetAll();
            if (flags.Count == 0)
            {
                return "None";
            }

            string[] keys = new string[flags.Count];
            for (int index = 0; index < flags.Count; index++)
            {
                keys[index] = flags[index].Key;
            }

            return string.Join(", ", keys);
        }

        private string GetSelectedState()
        {
            if (string.IsNullOrWhiteSpace(_key))
            {
                return "Key is empty";
            }

            if (!GetFlags().TryGet(_key, out FeatureFlagSnapshot flag))
            {
                return "Unregistered";
            }

            return $"Effective={flag.IsEnabled} · " +
                   $"Default={FormatDefault(flag)} · " +
                   $"Remote={FormatNullable(flag.RemoteValue)} · " +
                   $"Override={FormatNullable(flag.OverrideValue)}";
        }

        private Task SetDefaultAsync(
            bool value,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            GetFlags().RegisterDefault(RequireKey(), value);
            return Task.CompletedTask;
        }

        private Task SetRemoteAsync(
            bool? value,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            GetFlags().SetRemote(RequireKey(), value);
            return Task.CompletedTask;
        }

        private Task SetOverrideAsync(
            bool? value,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            GetFlags().SetOverride(RequireKey(), value);
            return Task.CompletedTask;
        }

        private Task ClearRemoteAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            GetFlags().ClearRemote();
            return Task.CompletedTask;
        }

        private Task ClearOverridesAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            GetFlags().ClearOverrides();
            return Task.CompletedTask;
        }

        private IFeatureFlagService GetFlags()
        {
            return _services.Get<IFeatureFlagService>();
        }

        private string RequireKey()
        {
            if (string.IsNullOrWhiteSpace(_key))
            {
                throw new InvalidOperationException(
                    "Feature flag key is empty.");
            }

            return _key.Trim();
        }

        private static string FormatNullable(bool? value)
        {
            return value.HasValue
                ? value.Value.ToString()
                : "None";
        }

        private static string FormatDefault(FeatureFlagSnapshot flag)
        {
            return flag.HasDefaultValue
                ? flag.DefaultValue.ToString()
                : "None";
        }
    }
}
