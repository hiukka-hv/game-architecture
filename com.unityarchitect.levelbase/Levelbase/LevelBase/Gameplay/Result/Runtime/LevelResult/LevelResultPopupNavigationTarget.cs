using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityEngine;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class LevelResultPopupNavigationTarget : UnityUINavigationPopup<LevelOutcome>
    {
        internal LevelOutcome Current { get; private set; }

        internal event Action<LevelOutcome> Prepared;

        protected override UniTask OnPrepareAsync(LevelOutcome payload, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Current = payload ?? throw new ArgumentNullException(nameof(payload));
            Prepared?.Invoke(payload);
            return UniTask.CompletedTask;
        }
    }
}
