using System;
using UnityEngine;
using UnityArchitect.Systems.Input;
using InputVector2 = System.Numerics.Vector2;
using Game.Gameplay;

namespace Game.Mission
{
    internal sealed class GameplayInputReader : IDisposable
    {
        private readonly IInputValueAction<InputVector2> _moveAction;
        private bool _disposed;
        private bool _movementEnabled = true;
        private Vector2 _movement;

        public Vector2 Movement =>
            _movementEnabled && !_disposed
                ? _movement
                : Vector2.zero;

        public GameplayInputReader(IInputService input, string mapId, string moveActionId)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            _moveAction = input
                .GetMap(mapId)
                .GetValueAction<InputVector2>(moveActionId);

            try
            {
                _moveAction.ValueChanged += OnMovementChanged;
                _moveAction.Canceled += OnMovementCanceled;
                _movement = Clamp(_moveAction.Value);
            }
            catch (Exception initializationException)
            {
                try
                {
                    Dispose();
                }
                catch (Exception cleanupException)
                {
                    throw new AggregateException("Input reader initialization and cleanup failed.", initializationException, cleanupException);
                }
                throw;
            }
        }

        public void SetMovementEnabled(bool isEnabled)
        {
            ThrowIfDisposed();
            _movementEnabled = isEnabled;

            if (!isEnabled)
            {
                _movement = Vector2.zero;
            }
            else
            {
                _movement = Clamp(_moveAction.Value);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _movement = Vector2.zero;
            try
            {
                _moveAction.ValueChanged -= OnMovementChanged;
            }
            finally
            {
                _moveAction.Canceled -= OnMovementCanceled;
            }
        }

        private void OnMovementChanged(InputVector2 value)
        {
            if (_movementEnabled && !_disposed)
            {
                _movement = Clamp(value);
            }
        }

        private void OnMovementCanceled()
        {
            if (!_disposed)
            {
                _movement = Vector2.zero;
            }
        }

        private static Vector2 Clamp(InputVector2 value)
        {
            if (float.IsNaN(value.X) || float.IsInfinity(value.X) || float.IsNaN(value.Y) || float.IsInfinity(value.Y))
            {
                return Vector2.zero;
            }

            return Vector2.ClampMagnitude(new Vector2(value.X, value.Y), 1f);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GameplayInputReader));
            }
        }
    }
}
