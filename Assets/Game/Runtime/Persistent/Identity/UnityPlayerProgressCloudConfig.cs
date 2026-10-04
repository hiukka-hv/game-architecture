using System;
using System.Collections.Generic;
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
        private static readonly IReadOnlyDictionary<string, Func<IAuthenticationService, PlayerLoginCredential, Task>>
            Exchanges = new Dictionary<string, Func<IAuthenticationService, PlayerLoginCredential, Task>>
            {
                ["unity.player.accounts"] = ExchangePlayerAccountsAsync
            };

        [SerializeField]
        private UnityPlayerAuthenticationConfig authentication;

        public UnityPlayerAuthenticationConfig Authentication => authentication;
        public override string CloudId => "unity.cloud";
        public override bool SupportsLogin(string providerId) => Exchanges.ContainsKey(providerId);

        public override void Validate()
        {
            base.Validate();
            if (authentication == null || string.IsNullOrWhiteSpace(authentication.EnvironmentName) ||
                authentication.EnvironmentName.Length > 64 ||
                authentication.EnvironmentName != authentication.EnvironmentName.Trim())
            {
                throw new InvalidOperationException("Unity cloud requires its environment configuration.");
            }
        }

        public override PlayerCloudRuntime CreateRuntime(string hostId, IMainThreadDispatcher dispatcher)
        {
            IReadOnlyList<PlayerLoginProviderConfig> selected = CaptureLogins(hostId);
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
                            Exchanges[login.ProviderId]));
                    }
                    return adapters;
                });
            return new PlayerCloudRuntime(CloudId, runtime,
                () => ready.Count > 0 ? runtime.InitializeAsync() : Task.CompletedTask,
                () => ready.Count == 0 && selected.Count > 0 ? unavailable : runtime.UnavailableReason,
                session => new UnityCloudSaveProgressSession(AuthenticationService.Instance, dispatcher,
                    session.Authority.Substring("ugs/".Length), session.EnvironmentId, 1024 * 1024), dispatcher);
        }

        private static Task ExchangePlayerAccountsAsync(IAuthenticationService authentication,
            PlayerLoginCredential credential)
        {
            if (credential.Kind != "access.token")
            {
                throw new InvalidOperationException("Unity Player Accounts requires an access token credential.");
            }
            return authentication.SignInWithUnityAsync(credential.Secret);
        }
    }
}
