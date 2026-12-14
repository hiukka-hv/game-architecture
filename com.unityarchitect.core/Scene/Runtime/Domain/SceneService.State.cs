using System;
using System.Collections.Generic;
using UnityArchitect.Core.Async;

namespace UnityArchitect.Systems.Scene
{
    // State queries and change notification. Changes are detected by comparing the current state with the last
    // published one after each exclusive operation, so every transition is reported once and in order.
    internal sealed partial class SceneService
    {
        private readonly Dictionary<string, SceneState> _publishedStates =
            new Dictionary<string, SceneState>(StringComparer.Ordinal);
        private readonly object _publishLock = new object();
        private string _publishedActiveSceneId;

        public event Action<SceneStateChange> SceneStateChanged;

        public event Action<string> ActiveSceneChanged;

        public string ActiveSceneId
        {
            get
            {
                ThrowIfDisposed();

                lock (_stateLock)
                {
                    return _activeSceneId;
                }
            }
        }

        public IReadOnlyList<string> LoadedSceneIds
        {
            get
            {
                ThrowIfDisposed();

                lock (_stateLock)
                {
                    return _loadOrder.ToArray();
                }
            }
        }

        public SceneState GetState(string sceneId)
        {
            ThrowIfDisposed();
            ValidateSceneId(sceneId);

            lock (_stateLock)
            {
                return GetStateLocked(sceneId);
            }
        }

        private SceneState GetStateLocked(string sceneId)
        {
            if (!_operations.TryGetValue(sceneId, out ISceneOperation operation))
            {
                return SceneState.Unloaded;
            }

            if (operation.IsEntered)
            {
                return SceneState.Entered;
            }

            if (operation.IsInitialized)
            {
                return SceneState.Initialized;
            }

            return operation.IsContentActivated ? SceneState.ContentActivated : SceneState.Loaded;
        }

        private void PublishChanges()
        {
            List<SceneStateChange> changes = null;
            string activeSceneId;
            bool activeChanged;

            lock (_publishLock)
            {
                lock (_stateLock)
                {
                    var sceneIds = new List<string>(_operations.Keys);

                    foreach (string publishedId in _publishedStates.Keys)
                    {
                        if (!_operations.ContainsKey(publishedId))
                        {
                            sceneIds.Add(publishedId);
                        }
                    }

                    foreach (string sceneId in sceneIds)
                    {
                        SceneState current = GetStateLocked(sceneId);
                        _publishedStates.TryGetValue(sceneId, out SceneState previous);

                        if (current == previous)
                        {
                            continue;
                        }

                        changes = changes ?? new List<SceneStateChange>();
                        changes.Add(new SceneStateChange(sceneId, previous, current));

                        if (current == SceneState.Unloaded)
                        {
                            _publishedStates.Remove(sceneId);
                        }
                        else
                        {
                            _publishedStates[sceneId] = current;
                        }
                    }

                    activeSceneId = _activeSceneId;
                }

                activeChanged = !string.Equals(activeSceneId, _publishedActiveSceneId, StringComparison.Ordinal);
                _publishedActiveSceneId = activeSceneId;
            }

            if (changes != null)
            {
                foreach (SceneStateChange change in changes)
                {
                    SafeEventInvoker.InvokeSafely(SceneStateChanged, change);
                }
            }

            if (activeChanged)
            {
                SafeEventInvoker.InvokeSafely(ActiveSceneChanged, activeSceneId);
            }
        }
    }
}
