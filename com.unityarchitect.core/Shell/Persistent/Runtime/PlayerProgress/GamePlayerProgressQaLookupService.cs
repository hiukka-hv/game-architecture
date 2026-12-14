using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Persistent
{
    /// <summary>Owns lookup cancellation and rejects results from obsolete input or cloud identities.</summary>
    internal sealed class GamePlayerProgressQaLookupService : ISceneServiceLifetime
    {
        private IPlayerProgressQaLookupProvider _provider;
        private CancellationTokenSource _cancellation;
        private Task _pending = Task.CompletedTask;
        private string _playerId = string.Empty;
        private string _context;
        private bool _isStopping;
        private int _generation;
        private PlayerProgressCloudReadResult _result;
        private string _message = string.Empty;
        private Task _close;

        internal string PlayerId => _playerId;
        internal bool IsBusy => !_pending.IsCompleted;
        internal string Message { get { RefreshContext(); return _message; } }
        internal PlayerProgressCloudReadResult Result { get { RefreshContext(); return _result; } }
        internal string UnavailableReason => _isStopping ? "Lookup is stopping." :
            _provider?.UnavailableReason ?? "This cloud has no QA lookup provider configured.";

        internal void Configure(IPlayerProgressQaLookupProvider provider)
        {
            if (_provider != null || IsBusy || _isStopping)
            {
                throw new InvalidOperationException("Configure QA lookup once before use.");
            }
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
            _context = provider.ContextId;
        }

        internal void SetPlayerId(string value)
        {
            value = value ?? string.Empty;
            if (value == _playerId)
            {
                return;
            }
            Invalidate();
            _playerId = value;
        }

        internal Task FetchAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RefreshContext();
            if (IsBusy || !string.IsNullOrEmpty(UnavailableReason))
            {
                throw new InvalidOperationException(IsBusy ? "A lookup is draining." : UnavailableReason);
            }
            if (string.IsNullOrWhiteSpace(_playerId) || _playerId != _playerId.Trim() || _playerId.Length > 512)
            {
                throw new ArgumentException("Enter a nonblank, unpadded Player ID of at most 512 characters.");
            }
            Invalidate();
            _cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _message = "Loading player snapshot...";
            _pending = FetchCoreAsync(_generation, _playerId, _context, _cancellation);
            return _pending;
        }

        internal void Cancel() => Invalidate();

        private async Task FetchCoreAsync(int generation, string playerId, string context,
            CancellationTokenSource cancellation)
        {
            try
            {
                PlayerProgressCloudReadResult result = await _provider.FetchAsync(playerId, cancellation.Token);
                RefreshContext();
                if (generation != _generation || context != _provider.ContextId || cancellation.IsCancellationRequested)
                {
                    return;
                }
                if (result == null || result.Profile.SubjectId != playerId ||
                    result.Profile.Kind != PlayerProgressProfileKind.Player)
                {
                    _message = "Lookup returned an invalid player identity.";
                    return;
                }
                _result = result;
                _message = result.Status.ToString();
            }
            catch (OperationCanceledException)
            {
                if (generation == _generation)
                {
                    _message = "Lookup cancelled.";
                }
            }
            catch (Exception)
            {
                if (generation == _generation)
                {
                    _message = "Lookup failed. Check the selected provider configuration and access.";
                }
            }
            finally
            {
                if (_cancellation == cancellation)
                {
                    _cancellation = null;
                }
                cancellation.Dispose();
            }
        }

        private void RefreshContext()
        {
            string context = _provider?.ContextId;
            if (context != _context)
            {
                Invalidate();
                _context = context;
            }
        }

        private void Invalidate()
        {
            _generation++;
            _result = null;
            _message = string.Empty;
            _cancellation?.Cancel();
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default) => CloseAsync().AsUniTask();

        private Task CloseAsync() => _close ?? (_close = CloseCoreAsync());

        private async Task CloseCoreAsync()
        {
            _isStopping = true;
            Invalidate();
            await _pending;
            if (_provider != null)
            {
                await _provider.CloseAsync();
            }
        }
    }
}
