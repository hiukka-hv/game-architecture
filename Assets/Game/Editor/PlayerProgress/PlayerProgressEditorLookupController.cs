using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;

namespace Game.Editor
{
    internal sealed class PlayerProgressEditorLookupController : IDisposable
    {
        private readonly IMainThreadDispatcher _dispatcher;
        private CancellationTokenSource _cancellation;
        private Task _pending = Task.CompletedTask;
        private long _generation;
        private bool _isDisposed;
        private string _context;

        internal PlayerProgressEditorLookupController(IMainThreadDispatcher dispatcher)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        }

        internal bool IsBusy => !_pending.IsCompleted;
        internal PlayerProgressCloudReadResult Result { get; private set; }
        internal string Error { get; private set; }
        internal Task Pending => _pending;

        internal void SelectContext(string context)
        {
            if (_context == context)
            {
                return;
            }
            _context = context;
            Invalidate();
        }

        internal void Invalidate()
        {
            _generation++;
            Result = null;
            Error = null;
            _cancellation?.Cancel();
        }

        internal Task FetchAsync(IPlayerProgressEditorLookupProvider provider, PlayerProgressCloudConfig cloud,
            string playerId)
        {
            if (_isDisposed || IsBusy)
            {
                throw new InvalidOperationException("Wait for lookup cleanup before starting another request.");
            }
            if (provider == null || cloud == null || !provider.Supports(cloud) ||
                !string.IsNullOrEmpty(provider.UnavailableReason))
            {
                throw new InvalidOperationException(provider?.UnavailableReason ?? "No lookup adapter available.");
            }
            if (string.IsNullOrWhiteSpace(playerId) || playerId != playerId.Trim() || playerId.Length > 512)
            {
                throw new ArgumentException("Enter a nonblank, unpadded Player ID of at most 512 characters.");
            }
            Invalidate();
            _cancellation?.Dispose();
            _cancellation = new CancellationTokenSource();
            long generation = _generation;
            _pending = RunAsync(provider, cloud, playerId, generation, _cancellation.Token);
            return _pending;
        }

        private async Task RunAsync(IPlayerProgressEditorLookupProvider provider, PlayerProgressCloudConfig cloud,
            string playerId, long generation, CancellationToken token)
        {
            try
            {
                PlayerProgressCloudReadResult result = await provider.FetchAsync(cloud, playerId, _dispatcher, token);
                if (_isDisposed || generation != _generation || token.IsCancellationRequested)
                {
                    return;
                }
                if (result == null || result.Profile.Kind != PlayerProgressProfileKind.Player ||
                    result.Profile.SubjectId != playerId)
                {
                    throw new InvalidOperationException("Lookup returned a different player identity.");
                }
                Result = result;
            }
            catch (OperationCanceledException)
            {
                if (!_isDisposed && generation == _generation)
                {
                    Error = "Lookup canceled.";
                }
            }
            catch (Exception)
            {
                if (!_isDisposed && generation == _generation)
                {
                    // Providers must not expose credential-bearing HTTP exceptions or response bodies.
                    Error = "Lookup failed. Check provider access, environment and connection, then retry.";
                }
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;
            Invalidate();
            _ = ReleaseAsync(_pending, _cancellation);
            _cancellation = null;
        }

        private static async Task ReleaseAsync(Task pending, CancellationTokenSource cancellation)
        {
            try
            {
                await pending;
            }
            finally
            {
                cancellation?.Dispose();
            }
        }
    }
}
