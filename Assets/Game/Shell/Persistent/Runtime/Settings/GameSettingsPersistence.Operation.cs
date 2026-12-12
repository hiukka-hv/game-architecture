using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using Game.Settings;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    internal sealed partial class GameSettingsPersistence
    {
        private sealed class Operation : IDisposable
        {
            private GameSettingsPersistence _owner;
            private readonly CancellationTokenSource _source;

            public Operation(GameSettingsPersistence owner, CancellationTokenSource source)
            {
                _owner = owner;
                _source = source;
            }

            public CancellationToken Token => _source.Token;

            public void Dispose()
            {
                GameSettingsPersistence owner = Interlocked.Exchange(ref _owner, null);
                if (owner == null)
                {
                    return;
                }

                try
                {
                    _source.Dispose();
                }
                finally
                {
                    lock (owner._stateGate)
                    {
                        if (--owner._operationCount == 0)
                        {
                            owner._operationsDrained.TrySetResult(true);
                        }
                    }
                }
            }
        }
    }
}
