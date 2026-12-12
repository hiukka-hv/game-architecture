using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Persistent.IAP;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;

namespace Game.Persistent
{
    /// <summary>
    /// Applies the remove-ads purchase to <see cref="AdRemoval"/> at startup and right after it is bought. Does nothing
    /// when the game has no IAP entitlement.
    /// </summary>
    internal sealed class AdRemovalEntitlementSync : ISceneServiceLifetime
    {
        private readonly AdRemoval _removal;
        private readonly GameIAPEntitlementRepository _entitlement;
        private readonly IReadOnlyList<string> _removedByPurchase;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly ILogService _log;

        public AdRemovalEntitlementSync(AdRemoval removal, GameIAPEntitlementRepository entitlement,
            IReadOnlyList<string> removedByPurchase, IMainThreadDispatcher dispatcher, ILogService logging)
        {
            _removal = removal ?? throw new ArgumentNullException(nameof(removal));
            _entitlement = entitlement;
            _removedByPurchase = removedByPurchase ?? throw new ArgumentNullException(nameof(removedByPurchase));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _log = (logging ?? throw new ArgumentNullException(nameof(logging))).For<AdRemovalEntitlementSync>();
        }

        public async UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            if (_entitlement == null)
            {
                return;
            }

            _entitlement.Granted += OnGranted;
            try
            {
                if (await _entitlement.IsGrantedAsync(cancellationToken))
                {
                    await _dispatcher.InvokeAsync(Apply, cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                // Ads stay on when the purchase cannot be read; the next purchase or launch applies it.
                _log.Error("The remove-ads purchase could not be read.", exception);
            }
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            if (_entitlement != null)
            {
                _entitlement.Granted -= OnGranted;
            }

            return UniTask.CompletedTask;
        }

        private void OnGranted()
        {
            _ = _dispatcher.InvokeAsync(Apply, CancellationToken.None);
        }

        private void Apply()
        {
            _removal.SetPurchased(_removedByPurchase);
        }
    }
}
