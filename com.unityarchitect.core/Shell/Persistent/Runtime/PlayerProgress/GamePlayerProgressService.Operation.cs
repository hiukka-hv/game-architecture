using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    public sealed partial class GamePlayerProgressService
    {
        public sealed class Operation : IDisposable
        {
            private GamePlayerProgressService _owner;

            internal Operation(GamePlayerProgressService owner, PlayerProgressSession session)
            {
                _owner = owner;
                Session = session;
            }

            internal PlayerProgressSession Session { get; }

            public void RequireActive(PlayerProgressSession session)
            {
                if (_owner == null || !ReferenceEquals(Session, session))
                {
                    throw new InvalidOperationException("Expired or foreign progress operation.");
                }
            }

            public Task<PlayerProgressCommitResult> CommitAsync(PlayerProgressDraft draft, bool persist,
                CancellationToken cancellationToken = default)
            {
                RequireActive(Session);
                return _owner.CommitCoreAsync(Session, draft, persist, cancellationToken);
            }

            public void Dispose()
            {
                GamePlayerProgressService owner = _owner;
                if (owner == null)
                {
                    return;
                }
                _owner = null;
                if (--owner._operationCount == 0)
                {
                    owner._operationsDrained.TrySetResult(true);
                }
            }
        }
    }
}
