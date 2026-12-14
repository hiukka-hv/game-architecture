using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Platforms.Unity.UINavigation;
using Game.Gameplay;

namespace Game.Mission
{
    [DisallowMultipleComponent]
    public sealed class ResultPopupNavigationTarget :
        UnityUINavigationPopup<MissionResult>
    {
        private MissionResult? _currentResult;

        internal event Action<MissionResult> ResultPrepared;

        internal bool TryGetCurrentResult(out MissionResult result)
        {
            if (_currentResult.HasValue)
            {
                result = _currentResult.Value;
                return true;
            }

            result = default;
            return false;
        }

        protected override UniTask OnPrepareAsync(
            MissionResult payload,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            payload.Validate();
            _currentResult = payload;
            ResultPrepared?.Invoke(payload);
            return UniTask.CompletedTask;
        }
    }
}
