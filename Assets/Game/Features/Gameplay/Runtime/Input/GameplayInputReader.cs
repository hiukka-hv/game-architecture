using System;
using UnityEngine;
using UnityArchitect.Systems.Input;
using InputVector2 = System.Numerics.Vector2;

namespace Game.Gameplay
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

        public GameplayInputReader(
            IInputService input,
            string mapId,
            string moveActionId)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            _moveAction = input
                .GetMap(mapId)
                .GetValueAction<InputVector2>(moveActionId);

            _moveAction.ValueChanged += OnMovementChanged;
            _moveAction.Canceled += OnMovementCanceled;
            _movement = Clamp(_moveAction.Value);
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

            _moveAction.ValueChanged -= OnMovementChanged;
            _moveAction.Canceled -= OnMovementCanceled;
            _movement = Vector2.zero;
            _disposed = true;
        }

        private void OnMovementChanged(InputVector2 value)
        {
            if (_movementEnabled)
            {
                _movement = Clamp(value);
            }
        }

        private void OnMovementCanceled()
        {
            _movement = Vector2.zero;
        }

        private static Vector2 Clamp(InputVector2 value) =>
            Vector2.ClampMagnitude(
                new Vector2(value.X, value.Y),
                1f);

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GameplayInputReader));
            }
        }
    }
}
