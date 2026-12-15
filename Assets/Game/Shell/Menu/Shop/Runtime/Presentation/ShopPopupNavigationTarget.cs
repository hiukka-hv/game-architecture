using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityEngine;

namespace Game.Shop
{
    /// <summary>
    /// The Shop popup's navigation target. Keeps the <see cref="ShopRequest"/> it opened with; a Shop opened without
    /// one reports the placement set on its <see cref="ShopPresenterBinder"/>. Main thread only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopPopupNavigationTarget : UnityUINavigationPopup<ShopRequest>
    {
        public ShopRequest Current { get; private set; }

        protected override UniTask OnPrepareAsync(ShopRequest payload, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Current = payload;
            return UniTask.CompletedTask;
        }
    }
}
