using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Authentication.PlayerAccounts;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Authentication
{
    /// <summary>Compatibility composition of the reusable UPA login and Unity's credential exchange.</summary>
    public sealed class UnityPlayerAccountsSignInProvider : IUnityAuthenticationSignInProvider
    {
        private readonly UnityAuthenticationLoginAdapter _adapter;

        public UnityPlayerAccountsSignInProvider(IPlayerAccountService accounts,
            IMainThreadDispatcher dispatcher, string clientId)
        {
            _adapter = new UnityAuthenticationLoginAdapter(
                new UnityPlayerAccountsLoginProvider(accounts, dispatcher, clientId), dispatcher,
                (authentication, credential) => authentication.SignInWithUnityAsync(credential.Secret));
        }

        public static string GetConfiguredClientId() => UnityPlayerAccountsLoginProvider.GetConfiguredClientId();
        public string Id => _adapter.Id;
        public bool HasPendingWork => _adapter.HasPendingWork;
        public bool RequiresRecovery => _adapter.RequiresRecovery;
        public Task SignInAsync(IAuthenticationService authentication, CancellationToken cancellationToken) =>
            _adapter.SignInAsync(authentication, cancellationToken);
        public Task SignOutAsync() => _adapter.SignOutAsync();
        public Task CloseAsync() => _adapter.CloseAsync();
    }
}
