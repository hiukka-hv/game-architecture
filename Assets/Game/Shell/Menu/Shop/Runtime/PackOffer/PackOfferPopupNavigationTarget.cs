using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityEngine;

namespace Game.Shop
{
    /// <summary>Receives the <see cref="ShopRequest"/> a pack offer popup opens with. Main thread only.</summary>
    [DisallowMultipleComponent]
    public sealed class PackOfferPopupNavigationTarget : UnityUINavigationPopup<ShopRequest>
    {
        internal ShopRequest Current { get; private set; }

        protected override UniTask OnPrepareAsync(ShopRequest payload, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Current = payload ?? throw new ArgumentNullException(nameof(payload));
            return UniTask.CompletedTask;
        }
    }
}
