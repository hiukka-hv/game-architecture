using System;
using System.Threading;
using UnityArchitect.Systems.Logging;

namespace UnityArchitect.Platforms.Unity.Lifecycle
{
    internal sealed class UnityLifecycle :
        IUnityLifecycle,
        IDisposable
    {
        private readonly object _gate = new object();
        private readonly ILogService _log;
        private Action[] _updated = Array.Empty<Action>();
        private Action[] _lateUpdated = Array.Empty<Action>();
        private Action[] _fixedUpdated = Array.Empty<Action>();
        private Action<bool>[] _focusChanged =
            Array.Empty<Action<bool>>();
        private Action<bool>[] _pauseChanged =
            Array.Empty<Action<bool>>();
        private Action[] _lowMemory = Array.Empty<Action>();
        private Action[] _quitting = Array.Empty<Action>();
        private int _hasFocus;
        private int _isPaused;
        private int _isQuitting;
        private int _disposed;

        internal event Action Disposed;

        public bool HasFocus =>
            Volatile.Read(ref _hasFocus) != 0;

        public bool IsPaused =>
            Volatile.Read(ref _isPaused) != 0;

        public bool IsQuitting =>
            Volatile.Read(ref _isQuitting) != 0;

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

        public event Action LowMemory
        {
            add => Add(ref _lowMemory, value);
            remove => Remove(ref _lowMemory, value);
        }

        public event Action Quitting
        {
            add => Add(ref _quitting, value);
            remove => Remove(ref _quitting, value);
        }

        public UnityLifecycle(
            ILogService logging,
            bool hasFocus)
        {
            _log = logging
                ?.ForSource("Lifecycle")
                ?? throw new ArgumentNullException(nameof(logging));
            _hasFocus = hasFocus ? 1 : 0;
        }

        public void RaiseUpdate()
        {
            Invoke(GetSnapshot(ref _updated), "Update");
        }

        public void RaiseLateUpdate()
        {
            Invoke(GetSnapshot(ref _lateUpdated), "LateUpdate");
        }

        public void RaiseFixedUpdate()
        {
            Invoke(GetSnapshot(ref _fixedUpdated), "FixedUpdate");
        }

        public void RaiseFocusChanged(bool hasFocus)
        {
            if (!TrySetState(ref _hasFocus, hasFocus))
            {
                return;
            }

            Invoke(
                GetSnapshot(ref _focusChanged),
                hasFocus,
                "focus change");
        }

        public void RaisePauseChanged(bool paused)
        {
            if (!TrySetState(ref _isPaused, paused))
            {
                return;
            }

            Invoke(
                GetSnapshot(ref _pauseChanged),
                paused,
                "pause change");
        }

        public void RaiseLowMemory()
        {
            Invoke(
                GetSnapshot(ref _lowMemory),
                "low-memory warning");
        }

        public void RaiseQuitting()
        {
            if (!TrySetState(ref _isQuitting, true))
            {
                return;
            }

            Invoke(
                GetSnapshot(ref _quitting),
                "application quit");
        }

        public void Dispose()
        {
            Action disposed;

            lock (_gate)
            {
                if (_disposed != 0)
                {
                    return;
                }

                Volatile.Write(ref _disposed, 1);
                Volatile.Write(
                    ref _updated,
                    Array.Empty<Action>());
                Volatile.Write(
                    ref _lateUpdated,
                    Array.Empty<Action>());
                Volatile.Write(
                    ref _fixedUpdated,
                    Array.Empty<Action>());
                Volatile.Write(
                    ref _focusChanged,
                    Array.Empty<Action<bool>>());
                Volatile.Write(
                    ref _pauseChanged,
                    Array.Empty<Action<bool>>());
                Volatile.Write(
                    ref _lowMemory,
                    Array.Empty<Action>());
                Volatile.Write(
                    ref _quitting,
                    Array.Empty<Action>());
                disposed = Disposed;
                Disposed = null;
            }

            disposed?.Invoke();
        }

        private TDelegate[] GetSnapshot<TDelegate>(
            ref TDelegate[] handlers)
            where TDelegate : Delegate
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return Array.Empty<TDelegate>();
            }

            return Volatile.Read(ref handlers);
        }

        private bool TrySetState(
            ref int state,
            bool value)
        {
            int next = value ? 1 : 0;

            lock (_gate)
            {
                if (_disposed != 0 || state == next)
                {
                    return false;
                }

                Volatile.Write(ref state, next);
                return true;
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
                Volatile.Write(ref handlers, updated);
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
                if (_disposed != 0)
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
                Volatile.Write(ref handlers, updated);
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
            try
            {
                _log.Error(
                    $"A Unity lifecycle {eventName} subscriber failed.",
                    exception);
            }
            catch (Exception loggingException)
            {
                UnityEngine.Debug.LogException(exception);
                UnityEngine.Debug.LogException(loggingException);
            }
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                throw new ObjectDisposedException(nameof(UnityLifecycle));
            }
        }
    }
}
