using System;
using UnityArchitect.Systems.Logging;

namespace UnityArchitect.Platforms.Unity.Lifecycle
{
    internal sealed class UnityLifecycle :
        IUnityLifecycle,
        IDisposable
    {
        private readonly object _gate = new object();
        private readonly ILogger _logger;
        private Action[] _updated = Array.Empty<Action>();
        private Action[] _lateUpdated = Array.Empty<Action>();
        private Action[] _fixedUpdated = Array.Empty<Action>();
        private Action<bool>[] _focusChanged =
            Array.Empty<Action<bool>>();
        private Action<bool>[] _pauseChanged =
            Array.Empty<Action<bool>>();
        private Action[] _quitting = Array.Empty<Action>();
        private bool _disposed;

        internal event Action Disposed;

        public event Action Updated
        {
            add => Add(ref _updated, value);
            remove => Remove(ref _updated, value);
        }

        public event Action LateUpdated
        {
            add => Add(ref _lateUpdated, value);
            remove => Remove(ref _lateUpdated, value);
        }

        public event Action FixedUpdated
        {
            add => Add(ref _fixedUpdated, value);
            remove => Remove(ref _fixedUpdated, value);
        }

        public event Action<bool> FocusChanged
        {
            add => Add(ref _focusChanged, value);
            remove => Remove(ref _focusChanged, value);
        }

        public event Action<bool> PauseChanged
        {
            add => Add(ref _pauseChanged, value);
            remove => Remove(ref _pauseChanged, value);
        }

        public event Action Quitting
        {
            add => Add(ref _quitting, value);
            remove => Remove(ref _quitting, value);
        }

        public UnityLifecycle(ILogger logger)
        {
            _logger = logger
                ?? throw new ArgumentNullException(nameof(logger));
        }

        public void RaiseUpdate()
        {
            Invoke(GetSnapshot(_updated), "Update");
        }

        public void RaiseLateUpdate()
        {
            Invoke(GetSnapshot(_lateUpdated), "LateUpdate");
        }

        public void RaiseFixedUpdate()
        {
            Invoke(GetSnapshot(_fixedUpdated), "FixedUpdate");
        }

        public void RaiseFocusChanged(bool hasFocus)
        {
            Invoke(
                GetSnapshot(_focusChanged),
                hasFocus,
                "focus change");
        }

        public void RaisePauseChanged(bool paused)
        {
            Invoke(
                GetSnapshot(_pauseChanged),
                paused,
                "pause change");
        }

        public void RaiseQuitting()
        {
            Invoke(GetSnapshot(_quitting), "application quit");
        }

        public void Dispose()
        {
            Action disposed;

            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _updated = Array.Empty<Action>();
                _lateUpdated = Array.Empty<Action>();
                _fixedUpdated = Array.Empty<Action>();
                _focusChanged = Array.Empty<Action<bool>>();
                _pauseChanged = Array.Empty<Action<bool>>();
                _quitting = Array.Empty<Action>();
                disposed = Disposed;
                Disposed = null;
            }

            disposed?.Invoke();
        }

        private TDelegate[] GetSnapshot<TDelegate>(
            TDelegate[] handlers)
        {
            lock (_gate)
            {
                return _disposed
                    ? Array.Empty<TDelegate>()
                    : handlers;
            }
        }

        private void Add<TDelegate>(
            ref TDelegate[] handlers,
            TDelegate handler)
            where TDelegate : Delegate
        {
            if (handler == null)
            {
                return;
            }

            lock (_gate)
            {
                ThrowIfDisposed();
                TDelegate[] updated =
                    new TDelegate[handlers.Length + 1];
                Array.Copy(handlers, updated, handlers.Length);
                updated[updated.Length - 1] = handler;
                handlers = updated;
            }
        }

        private void Remove<TDelegate>(
            ref TDelegate[] handlers,
            TDelegate handler)
            where TDelegate : Delegate
        {
            if (handler == null)
            {
                return;
            }

            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                int removedIndex = -1;
                for (int index = handlers.Length - 1;
                     index >= 0;
                     index--)
                {
                    if (Equals(handlers[index], handler))
                    {
                        removedIndex = index;
                        break;
                    }
                }

                if (removedIndex < 0)
                {
                    return;
                }

                TDelegate[] updated =
                    new TDelegate[handlers.Length - 1];
                Array.Copy(
                    handlers,
                    0,
                    updated,
                    0,
                    removedIndex);
                Array.Copy(
                    handlers,
                    removedIndex + 1,
                    updated,
                    removedIndex,
                    handlers.Length - removedIndex - 1);
                handlers = updated;
            }
        }

        private void Invoke(Action[] handlers, string eventName)
        {
            for (int index = 0; index < handlers.Length; index++)
            {
                try
                {
                    handlers[index]();
                }
                catch (Exception exception)
                {
                    LogFailure(eventName, exception);
                }
            }
        }

        private void Invoke(
            Action<bool>[] handlers,
            bool value,
            string eventName)
        {
            for (int index = 0; index < handlers.Length; index++)
            {
                try
                {
                    handlers[index](value);
                }
                catch (Exception exception)
                {
                    LogFailure(eventName, exception);
                }
            }
        }

        private void LogFailure(
            string eventName,
            Exception exception)
        {
            _logger.Log(
                LogLevel.Error,
                $"A Unity lifecycle {eventName} subscriber failed.",
                exception);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UnityLifecycle));
            }
        }
    }
}
