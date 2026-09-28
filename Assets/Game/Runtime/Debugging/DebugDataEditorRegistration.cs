using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Debugging
{
    internal sealed class DebugDataEditorRegistration : ISceneServiceLifetime
    {
        private readonly DebugDataEditorRegistry _registry;
        private readonly Func<IDebugDataEditor[]> _create;
        private IDebugDataEditor[] _editors;
        private int _registered;
        private bool _stopped;

        public DebugDataEditorRegistration(DebugDataEditorRegistry registry, Func<IDebugDataEditor[]> create)
        {
            _registry = registry;
            _create = create ?? throw new ArgumentNullException(nameof(create));
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_stopped)
            {
                throw new InvalidOperationException("A stopped data registration cannot be restarted.");
            }
            if (_registry == null || _editors != null)
            {
                return UniTask.CompletedTask;
            }
            _editors = _create();
            foreach (IDebugDataEditor editor in _editors)
            {
                _registry.Register(editor);
                _registered++;
            }
            return UniTask.CompletedTask;
        }

        public async UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            _stopped = true;
            while (_registered > 0)
            {
                await _registry.UnregisterAsync(_editors[_registered - 1]);
                _registered--;
            }
        }
    }
}
