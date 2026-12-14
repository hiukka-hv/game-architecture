using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Time;
using Game.Gameplay;

namespace Game.Mission
{
    [DisallowMultipleComponent]
    public sealed class GameplayPlayerMotor : MonoBehaviour, IDisposable
    {
        [SerializeField]
        private RectTransform body;

        private GameplayInputReader _input;
        private IUnityLifecycle _lifecycle;
        private IGameClock _gameClock;
        private RectTransform _movementBounds;
        private float _speed;
        private bool _initialized;
        private bool _disposed;

        public RectTransform Body
        {
            get
            {
                if (body == null)
                {
                    throw new InvalidOperationException(
                        $"Gameplay player '{name}' body is not assigned.");
                }

                return body;
            }
        }

        internal void Initialize(
            GameplayInputReader input,
            IUnityLifecycle lifecycle,
            IGameClock gameClock,
            RectTransform movementBounds,
            float speed)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GameplayPlayerMotor));
            }

            if (_initialized)
            {
                throw new InvalidOperationException(
                    $"Gameplay player '{name}' is already initialized.");
            }

            if (input == null) throw new ArgumentNullException(nameof(input));
            if (lifecycle == null) throw new ArgumentNullException(nameof(lifecycle));
            if (gameClock == null) throw new ArgumentNullException(nameof(gameClock));
            if (movementBounds == null) throw new ArgumentNullException(nameof(movementBounds));

            if (float.IsNaN(speed) || float.IsInfinity(speed) || speed <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(speed));
            }

            _ = Body;
            _input = input;
            _lifecycle = lifecycle;
            _gameClock = gameClock;
            _movementBounds = movementBounds;
            _speed = speed;
            try
            {
                _lifecycle.Updated += Move;
                _initialized = true;
            }
            catch (Exception initializationException)
            {
                try
                {
                    _lifecycle.Updated -= Move;
                }
                catch (Exception cleanupException)
                {
                    throw new AggregateException("Player initialization and cleanup failed.", initializationException, cleanupException);
                }
                finally
                {
                    _lifecycle = null;
                }
                throw;
            }
        }

        internal void ResetPosition()
        {
            ThrowIfUnavailable();
            Body.anchoredPosition = Vector2.zero;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _initialized = false;
            IUnityLifecycle lifecycle = _lifecycle;
            _lifecycle = null;
            if (lifecycle != null)
            {
                lifecycle.Updated -= Move;
            }
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void Move()
        {
            if (_disposed || !_initialized || _gameClock.IsPaused)
            {
                return;
            }

            Vector2 movement = _input.Movement;
            if (movement.sqrMagnitude <= 0f)
            {
                return;
            }

            RectTransform player = Body;
            Vector2 next = player.anchoredPosition +
                           movement * (_speed * _gameClock.DeltaTime);
            Rect bounds = _movementBounds.rect;
            Vector2 halfSize = player.rect.size * 0.5f;

            next.x = Mathf.Clamp(
                next.x,
                bounds.xMin + halfSize.x,
                bounds.xMax - halfSize.x);
            next.y = Mathf.Clamp(
                next.y,
                bounds.yMin + halfSize.y,
                bounds.yMax - halfSize.y);
            player.anchoredPosition = next;
        }

        private void ThrowIfUnavailable()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GameplayPlayerMotor));
            }

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    $"Gameplay player '{name}' is not initialized.");
            }
        }
    }
}
