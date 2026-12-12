using Unity.Services.Authentication.PlayerAccounts;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Authentication;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;

namespace Game.Persistent
{
    [CreateAssetMenu(fileName = "UnityPlayerAccountsLoginConfig", menuName = "Game/Cloud/Login/Unity Player Accounts")]
    public sealed class UnityPlayerAccountsLoginConfig : PlayerLoginProviderConfig
    {
        public override string ProviderId => "unity.player.accounts";
        public override string DisplayName => "Unity Player Accounts";
        public override bool SupportsHost(string hostId) => hostId == PlayerLoginPlatformCatalog.EditorId ||
            hostId == PlayerLoginPlatformCatalog.AndroidId || hostId == PlayerLoginPlatformCatalog.IosId ||
            hostId == PlayerLoginPlatformCatalog.WindowsId || hostId == PlayerLoginPlatformCatalog.MacosId ||
            hostId == PlayerLoginPlatformCatalog.LinuxId;
        public override string GetUnavailableReason() =>
            string.IsNullOrWhiteSpace(UnityPlayerAccountsLoginProvider.GetConfiguredClientId())
                ? "Configure Unity Player Accounts in Services > Authentication, " +
                    "then Refresh providers." : string.Empty;
        public override IPlayerLoginProvider CreateProvider(IMainThreadDispatcher dispatcher) =>
            new UnityPlayerAccountsLoginProvider(PlayerAccountService.Instance, dispatcher,
                UnityPlayerAccountsLoginProvider.GetConfiguredClientId());
    }
}
