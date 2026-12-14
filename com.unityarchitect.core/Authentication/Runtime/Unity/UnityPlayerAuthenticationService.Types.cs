using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Authentication
{
    public sealed partial class UnityPlayerAuthenticationService
    {
        /// <summary>Persisted non-secret context. Implementations must never store access or session tokens.</summary>
        public interface ISessionStore
        {
            PlayerAuthenticationSession Load();
            void Save(PlayerAuthenticationSession session);
            void Clear();
        }

        private sealed class Attempt
        {
            internal Attempt(CancellationToken token)
            {
                Cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            }

            internal CancellationTokenSource Cancellation { get; }
            internal TaskCompletionSource<PlayerAuthenticationResult> Completion { get; } =
                new TaskCompletionSource<PlayerAuthenticationResult>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }
}
