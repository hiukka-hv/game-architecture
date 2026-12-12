using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Save;

namespace Game.Persistent.IAP
{
    // The single owner of the entitlement save; its cache stays correct only while the purchase processor and
    // every reader share this instance. Calls are serialized and resume on the caller's context.
    internal sealed class GameIAPEntitlementRepository : IGameEntitlement
    {
        private const int SchemaVersion = 1;

        private readonly IVersionedSaveService _saveService;
        private readonly string _saveKey;
        private readonly SemaphoreSlim _operationGate =
            new SemaphoreSlim(1, 1);

        private bool _loaded;
        private bool _isGranted;

        public GameIAPEntitlementRepository(
            IVersionedSaveService saveService,
            string saveKey,
            string productId)
        {
            _saveService = saveService
                ?? throw new ArgumentNullException(nameof(saveService));
            SaveKeyValidator.Validate(saveKey);
            _saveKey = saveKey;
            ProductId = IAPProductId.Require(productId, nameof(productId));
        }

        public string ProductId { get; }

        /// <summary>Raised after a purchase grants the entitlement, outside the repository's lock.</summary>
        public event Action Granted;

        public async Task<bool> IsGrantedAsync(
            CancellationToken cancellationToken = default)
        {
            await _operationGate.WaitAsync(cancellationToken);
            try
            {
                await EnsureLoadedAsync(cancellationToken);
                return _isGranted;
            }
            finally
            {
                _operationGate.Release();
            }
        }

        internal async Task<bool> GrantAsync(
            string orderId,
            CancellationToken cancellationToken = default)
        {
            string normalizedOrderId = RequireOrderId(orderId);
            bool granted = await GrantLockedAsync(normalizedOrderId, cancellationToken);
            if (granted)
            {
                Granted?.Invoke();
            }

            return granted;
        }

        private async Task<bool> GrantLockedAsync(string normalizedOrderId, CancellationToken cancellationToken)
        {
            await _operationGate.WaitAsync(cancellationToken);
            try
            {
                await EnsureLoadedAsync(cancellationToken);
                if (_isGranted)
                {
                    return false;
                }

                var data = new GameIAPEntitlementData
                {
                    IsGranted = true,
                    GrantOrderId = normalizedOrderId,
                };

                await _saveService.SaveAsync(
                    _saveKey,
                    data,
                    SchemaVersion,
                    cancellationToken);

                _isGranted = true;
                return true;
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private async Task EnsureLoadedAsync(
            CancellationToken cancellationToken)
        {
            if (_loaded)
            {
                return;
            }

            VersionedSaveLoadResult<GameIAPEntitlementData> result =
                await _saveService.TryLoadAsync<GameIAPEntitlementData>(
                    _saveKey,
                    SchemaVersion,
                    cancellationToken);

            switch (result.Status)
            {
                case VersionedSaveLoadStatus.Succeeded:
                    ApplyLoaded(result.Value);
                    break;

                case VersionedSaveLoadStatus.NotFound:
                    _isGranted = false;
                    break;

                default:
                    throw new InvalidOperationException(
                        $"IAP entitlement save cannot be loaded: " +
                        $"{result.Status}. {result.Error}".Trim());
            }

            _loaded = true;
        }

        private void ApplyLoaded(GameIAPEntitlementData data)
        {
            if (data == null)
            {
                throw new InvalidOperationException(
                    "IAP entitlement load succeeded without a value.");
            }

            string orderId = data.GrantOrderId?.Trim() ?? string.Empty;
            if (data.IsGranted && orderId.Length == 0)
            {
                throw new InvalidOperationException(
                    "Granted IAP entitlement has no grant order identity.");
            }

            if (!data.IsGranted && orderId.Length > 0)
            {
                throw new InvalidOperationException(
                    "Ungranted IAP entitlement has an unexpected order identity.");
            }

            _isGranted = data.IsGranted;
        }

        private static string RequireOrderId(string orderId)
        {
            if (string.IsNullOrWhiteSpace(orderId))
            {
                throw new ArgumentException(
                    "IAP entitlement order id cannot be empty.",
                    nameof(orderId));
            }

            return orderId.Trim();
        }

        [Serializable]
        private sealed class GameIAPEntitlementData
        {
            public bool IsGranted;
            public string GrantOrderId;
        }
    }
}
