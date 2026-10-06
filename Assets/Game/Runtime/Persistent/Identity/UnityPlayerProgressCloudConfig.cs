using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Authentication;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;

namespace Game.Persistent
{
    [CreateAssetMenu(fileName = "UnityCloudConfig", menuName = "Game/Cloud/Unity Cloud")]
    public sealed class UnityPlayerProgressCloudConfig : PlayerProgressCloudConfig
    {
        private static readonly UnityCloudLoginExchangeRegistration PlayerAccountsExchange =
            new UnityCloudLoginExchangeRegistration("unity.player.accounts", "access.token",
                CaptureDefaultHosts(), ExchangePlayerAccountsAsync);

        [SerializeField, Tooltip("Additional credential exchanges. Unity Player Accounts is included by default.")]
        private UnityCloudLoginExchangeConfig[] exchanges = Array.Empty<UnityCloudLoginExchangeConfig>();

        [SerializeField]
        private UnityPlayerAuthenticationConfig authentication;

        [SerializeField]
        private UnityPlayerProgressCapacityConfig capacity = new UnityPlayerProgressCapacityConfig();

        [SerializeField]
        private UnityPlayerProgressTimingConfig timing = new UnityPlayerProgressTimingConfig();

        [SerializeField]
        private UnityPlayerProgressQaLookupConfig qaLookup = new UnityPlayerProgressQaLookupConfig();

        public override IPlayerProgressQaLookupProvider CreateQaLookupProvider(PlayerCloudRuntime runtime,
            IMainThreadDispatcher dispatcher)
        {
            qaLookup?.Validate();
            return qaLookup == null || !qaLookup.IsConfigured ? null :
                new UnityCloudCodeProgressQaLookupProvider(runtime, dispatcher,
                    qaLookup.ScriptName, CaptureCapacity(), CaptureTiming());
        }

        public UnityCloudSaveTimingOptions CaptureTiming()
            => (timing ?? new UnityPlayerProgressTimingConfig()).Capture();

        public UnityPlayerAuthenticationConfig Authentication => authentication;
        public UnityCloudSaveCapacityOptions CaptureCapacity()
            => (capacity ?? new UnityPlayerProgressCapacityConfig()).Capture();
        public override string CloudId => "unity.cloud";
        public override bool SupportsLogin(string providerId) =>
            providerId != null && CaptureExchanges().ContainsKey(providerId);

        /// <summary>Capture additive registrations. Duplicate IDs, including built-in collisions, are rejected.</summary>
        public IReadOnlyDictionary<string, UnityCloudLoginExchangeRegistration> CaptureExchanges()
        {
            if (exchanges == null)
            {
                throw new InvalidOperationException("The Unity cloud exchange list cannot be null.");
            }
            Dictionary<string, UnityCloudLoginExchangeRegistration> captured =
                new Dictionary<string, UnityCloudLoginExchangeRegistration>(StringComparer.Ordinal)
                {
                    [PlayerAccountsExchange.ProviderId] = PlayerAccountsExchange
                };
            foreach (UnityCloudLoginExchangeConfig config in exchanges)
            {
                if (config == null)
                {
                    throw new InvalidOperationException("Choose a config for every Unity cloud exchange entry.");
                }
                UnityCloudLoginExchangeRegistration registration = config.Capture() ??
                    throw new InvalidOperationException("The Unity cloud exchange configuration returned no registration.");
                foreach (string host in registration.SupportedHosts)
                {
                    PlatformCatalog.GetRequired(host);
                }
                if (captured.ContainsKey(registration.ProviderId))
                {
                    throw new InvalidOperationException($"Unity cloud repeats exchange '{registration.ProviderId}'.");
                }
                captured.Add(registration.ProviderId, registration);
            }
            return new ReadOnlyDictionary<string, UnityCloudLoginExchangeRegistration>(captured);
        }

        public override void Validate()
        {
            CaptureExchanges();
            base.Validate();
            CaptureCapacity();
            CaptureTiming();
            if (authentication == null || string.IsNullOrWhiteSpace(authentication.EnvironmentName) ||
                authentication.EnvironmentName.Length > 64 ||
                authentication.EnvironmentName != authentication.EnvironmentName.Trim())
            {
                throw new InvalidOperationException("Unity cloud requires its environment configuration.");
            }
        }

        public override PlayerCloudRuntime CreateRuntime(string hostId, IMainThreadDispatcher dispatcher)
        {
            UnityCloudSaveCapacityOptions options = CaptureCapacity();
            UnityCloudSaveTimingOptions capturedTiming = CaptureTiming();
            IReadOnlyList<PlayerLoginProviderConfig> selected = CaptureLogins(hostId);
            IReadOnlyDictionary<string, UnityCloudLoginExchangeRegistration> captured = CaptureExchanges();
            foreach (PlayerLoginProviderConfig login in selected)
            {
                if (!captured[login.ProviderId].SupportsHost(hostId))
                {
                    throw new InvalidOperationException(
                        $"Unity cloud exchange '{login.ProviderId}' does not support platform '{hostId}'.");
                }
            }
            List<PlayerLoginProviderConfig> ready = new List<PlayerLoginProviderConfig>();
            string unavailable = string.Empty;
            foreach (PlayerLoginProviderConfig login in selected)
            {
                string reason = login.GetUnavailableReason();
                if (string.IsNullOrEmpty(reason))
                {
                    ready.Add(login);
                }
                else if (string.IsNullOrEmpty(unavailable))
                {
                    unavailable = reason;
                }
            }
            UnityPlayerAuthenticationRuntime runtime = new UnityPlayerAuthenticationRuntime(authentication,
                dispatcher, sdk =>
                {
                    List<IUnityAuthenticationSignInProvider> adapters = new List<IUnityAuthenticationSignInProvider>();
                    foreach (PlayerLoginProviderConfig login in ready)
                    {
                        adapters.Add(new UnityAuthenticationLoginAdapter(login.CreateProvider(dispatcher), dispatcher,
                            captured[login.ProviderId].ExchangeAsync));
                    }
                    return adapters;
                });
            return new PlayerCloudRuntime(CloudId, runtime,
                () => ready.Count > 0 ? runtime.InitializeAsync() : Task.CompletedTask,
                () => ready.Count == 0 && selected.Count > 0 ? unavailable : runtime.UnavailableReason,
                session => new UnityCloudSaveProgressSession(AuthenticationService.Instance, dispatcher,
                    session.Authority.Substring("ugs/".Length), session.EnvironmentId, options, capturedTiming), dispatcher);
        }

        private static IEnumerable<string> CaptureDefaultHosts()
        {
            // Token exchange is platform-neutral; credential acquisition retains its own narrower capabilities.
            foreach (PlayerLoginPlatformDescriptor platform in PlayerLoginPlatformCatalog.Default.Platforms)
            {
                yield return platform.Id;
            }
        }

        private static Task ExchangePlayerAccountsAsync(IAuthenticationService authentication,
            PlayerLoginCredential credential)
        {
            return authentication.SignInWithUnityAsync(credential.Secret);
        }
    }
}
