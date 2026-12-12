using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    public sealed partial class GamePlayerProgressService : ISceneServiceLifetime
    {
        private readonly GamePlayerProgressCatalog _catalog;
        private readonly IVersionedSaveService _save;
        private readonly GamePlayerProgressSelectionStore _selection;
        private PlayerProgressProfile _startupGuest;
        private readonly DebugDataEditorRegistry _editors;
        private readonly SemaphoreSlim _lifecycleGate = new SemaphoreSlim(1, 1);
        private PlayerProgressSession _session;
        private IDebugDataEditor[] _registered;
        private int _registeredCount;
        private bool _isStopping;
        private bool _isStopped;
        private Task _shutdownTask;
        private int _operationCount;
        private TaskCompletionSource<bool> _operationsDrained;
        private Reload _reload;

        internal GamePlayerProgressService(GamePlayerProgressCatalog catalog, IVersionedSaveService save,
            DebugDataEditorRegistry editors = null, GamePlayerProgressSelectionStore selection = null)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _editors = editors;
            _selection = selection ?? new GamePlayerProgressSelectionStore(save);
        }

        public bool IsOpen => !_isStopping && !_isStopped && _session != null &&
            (_reload == null || _reload.IsReopened);
        public bool CanEditData => IsOpen && _reload == null && _operationCount == 0;
        internal bool CanChangeExternalData => IsOpen && _reload == null;

        public PlayerProgressSession Session => IsOpen
            ? _session : throw new InvalidOperationException("No active player progress session.");

        public event Action Changed;

        internal event Action<PlayerProgressDraft> CapturingData;
        internal event Action<PlayerProgressSession> RestoringData;

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return UniTask.CompletedTask;
        }
    }
}
