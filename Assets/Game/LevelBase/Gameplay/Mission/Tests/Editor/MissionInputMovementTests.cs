using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Gameplay;
using Game.Mission;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Time;
using InputVector2 = System.Numerics.Vector2;

namespace Game.Tests.Mission
{
    public sealed class MissionInputMovementTests
    {
        private GameObject _boundsObject;
        private GameObject _playerObject;
        private GameplayInputReader _reader;
        private GameplayPlayerMotor _motor;

        [TearDown]
        public void TearDown()
        {
            _motor?.Dispose();
            _reader?.Dispose();

            if (_playerObject != null)
            {
                UnityEngine.Object.DestroyImmediate(_playerObject);
            }

            if (_boundsObject != null)
            {
                UnityEngine.Object.DestroyImmediate(_boundsObject);
            }
        }

        [Test]
        public void Movement_WhenUpdated_ClampsInputAndStaysWithinBounds()
        {
            RecordingValueAction action = new RecordingValueAction("Move");
            _reader = new GameplayInputReader(
                new RecordingInputService(action),
                "Gameplay",
                "Move");
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock gameClock = new RecordingGameClock
            {
                DeltaTime = 0.5f
            };

            _boundsObject = new GameObject(
                "MovementBounds",
                typeof(RectTransform));
            RectTransform bounds =
                (RectTransform)_boundsObject.transform;
            bounds.sizeDelta = new Vector2(400f, 300f);

            _playerObject = new GameObject(
                "Player",
                typeof(RectTransform),
                typeof(GameplayPlayerMotor));
            RectTransform body = (RectTransform)_playerObject.transform;
            body.sizeDelta = new Vector2(20f, 20f);
            _motor = _playerObject.GetComponent<GameplayPlayerMotor>();
            SetField(_motor, "body", body);
            _motor.Initialize(_reader, lifecycle, gameClock, bounds, 100f);
            _motor.ResetPosition();

            action.SetValue(new InputVector2(2f, 0f));
            lifecycle.RaiseUpdated();
            Assert.That(body.anchoredPosition, Is.EqualTo(new Vector2(50f, 0f)));

            body.anchoredPosition = new Vector2(185f, 0f);
            lifecycle.RaiseUpdated();
            Assert.That(body.anchoredPosition.x, Is.EqualTo(190f));

            gameClock.IsPaused = true;
            action.SetValue(new InputVector2(-1f, 0f));
            lifecycle.RaiseUpdated();
            Assert.That(body.anchoredPosition.x, Is.EqualTo(190f));
        }

        [Test]
        public void InputReader_WhenDisabledOrDisposed_StopsPublishingMovement()
        {
            RecordingValueAction action = new RecordingValueAction("Move");
            _reader = new GameplayInputReader(
                new RecordingInputService(action),
                "Gameplay",
                "Move");

            action.SetValue(new InputVector2(0.25f, 0.75f));
            Assert.That(
                _reader.Movement,
                Is.EqualTo(new Vector2(0.25f, 0.75f)));

            _reader.SetMovementEnabled(false);
            action.SetValue(new InputVector2(1f, 0f));
            Assert.That(_reader.Movement, Is.EqualTo(Vector2.zero));

            _reader.SetMovementEnabled(true);
            Assert.That(_reader.Movement, Is.EqualTo(Vector2.right));

            _reader.Dispose();
            action.SetValue(new InputVector2(0f, 1f));
            Assert.That(_reader.Movement, Is.EqualTo(Vector2.zero));
            Assert.That(
                () => _reader.SetMovementEnabled(true),
                Throws.TypeOf<ObjectDisposedException>());
        }

        [TestCase(float.NaN, 0f)]
        [TestCase(0f, float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity, 1f)]
        public void InputReader_WhenValueIsNonFinite_ReturnsZero(float x, float y)
        {
            RecordingValueAction action = new RecordingValueAction("Move");
            action.SetValue(new InputVector2(x, y));
            _reader = new GameplayInputReader(new RecordingInputService(action), "Gameplay", "Move");
            Assert.That(_reader.Movement, Is.EqualTo(Vector2.zero));
            action.SetValue(new InputVector2(1f, 0f));
            action.SetValue(new InputVector2(x, y));
            Assert.That(_reader.Movement, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void InputReader_WhenInitialValueThrows_RemovesSubscriptions()
        {
            RecordingValueAction action = new RecordingValueAction("Move") { ThrowOnRead = true };
            Assert.Throws<InvalidOperationException>(() => new GameplayInputReader(new RecordingInputService(action), "Gameplay", "Move"));
            Assert.That(action.SubscriberCount, Is.Zero);
        }

        [Test]
        public void InputReader_WhenDisposedRepeatedly_RemovesSubscriptions()
        {
            RecordingValueAction action = new RecordingValueAction("Move");
            _reader = new GameplayInputReader(new RecordingInputService(action), "Gameplay", "Move");
            Assert.That(action.SubscriberCount, Is.EqualTo(2));
            _reader.Dispose();
            _reader.Dispose();
            Assert.That(action.SubscriberCount, Is.Zero);
        }

        [Test]
        public void Motor_WhenDisposedBeforeInitialization_RejectsInitialization()
        {
            _playerObject = new GameObject("Player", typeof(RectTransform), typeof(GameplayPlayerMotor));
            _motor = _playerObject.GetComponent<GameplayPlayerMotor>();
            _motor.Dispose();
            Assert.Throws<ObjectDisposedException>(() => _motor.Initialize(null, null, null, null, 1f));
        }

        [Test]
        public void Motor_WhenValidationFails_DoesNotSubscribeAndCanInitialize()
        {
            RecordingValueAction action = new RecordingValueAction("Move");
            _reader = new GameplayInputReader(new RecordingInputService(action), "Gameplay", "Move");
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock clock = new RecordingGameClock();
            _boundsObject = new GameObject("Bounds", typeof(RectTransform));
            _playerObject = new GameObject("Player", typeof(RectTransform), typeof(GameplayPlayerMotor));
            RectTransform bounds = (RectTransform)_boundsObject.transform;
            _motor = _playerObject.GetComponent<GameplayPlayerMotor>();
            SetField(_motor, "body", _playerObject.transform);
            Assert.Throws<ArgumentOutOfRangeException>(() => _motor.Initialize(_reader, lifecycle, clock, bounds, 0f));
            Assert.That(lifecycle.SubscriberCount, Is.Zero);
            _motor.Initialize(_reader, lifecycle, clock, bounds, 1f);
            Assert.That(lifecycle.SubscriberCount, Is.EqualTo(1));
            _motor.Dispose();
            _motor.Dispose();
            Assert.That(lifecycle.SubscriberCount, Is.Zero);
            Assert.Throws<ObjectDisposedException>(() => _motor.Initialize(_reader, lifecycle, clock, bounds, 1f));
        }

        private static void SetField(
            object target,
            string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(target, value);
        }

        private sealed class RecordingInputService : IInputService
        {
            private readonly RecordingInputMap _map;

            public IReadOnlyList<IInputMap> Maps => new[] { _map };
            public bool IsSuspended => false;

            public RecordingInputService(RecordingValueAction action)
            {
                _map = new RecordingInputMap(action);
            }

            public bool ContainsMap(string mapId) => mapId == _map.Id;

            public bool TryGetMap(string mapId, out IInputMap map)
            {
                map = ContainsMap(mapId) ? _map : null;
                return map != null;
            }

            public IInputMap GetMap(string mapId)
            {
                if (!TryGetMap(mapId, out IInputMap map))
                {
                    throw new InvalidOperationException();
                }

                return map;
            }

            public IInputMapHandle AcquireMap(string mapId) =>
                throw new NotSupportedException();

            public IInputSuspensionHandle AcquireSuspension() =>
                throw new NotSupportedException();

            public void EnableMap(string mapId) => GetMap(mapId).Enable();
            public void DisableMap(string mapId) => GetMap(mapId).Disable();
            public void DisableAll() => _map.Disable();
        }

        private sealed class RecordingInputMap : IInputMap
        {
            private readonly RecordingValueAction _action;

            public string Id => "Gameplay";
            public bool IsEnabled { get; private set; }
            public IReadOnlyList<IInputAction> Actions => new[] { _action };

            public RecordingInputMap(RecordingValueAction action)
            {
                _action = action;
            }

            public void Enable() => IsEnabled = true;
            public void Disable() => IsEnabled = false;
            public bool ContainsAction(string actionId) =>
                actionId == _action.Id;

            public bool TryGetAction(
                string actionId,
                out IInputAction action)
            {
                action = ContainsAction(actionId) ? _action : null;
                return action != null;
            }

            public IInputAction GetAction(string actionId)
            {
                if (!TryGetAction(actionId, out IInputAction action))
                {
                    throw new InvalidOperationException();
                }

                return action;
            }

            public bool TryGetValueAction<TValue>(
                string actionId,
                out IInputValueAction<TValue> action)
            {
                action = ContainsAction(actionId) &&
                         typeof(TValue) == typeof(InputVector2)
                    ? (IInputValueAction<TValue>)(object)_action
                    : null;
                return action != null;
            }

            public IInputValueAction<TValue> GetValueAction<TValue>(
                string actionId)
            {
                if (!TryGetValueAction(
                        actionId,
                        out IInputValueAction<TValue> action))
                {
                    throw new InvalidOperationException();
                }

                return action;
            }
        }

        private sealed class RecordingValueAction :
            IInputValueAction<InputVector2>
        {
            private InputVector2 _value;

            public string Id { get; }
            public bool IsEnabled => true;
            public InputActionPhase Phase => InputActionPhase.Waiting;
            public bool ThrowOnRead { get; set; }
            public int SubscriberCount => (Canceled?.GetInvocationList().Length ?? 0) + (ValueChanged?.GetInvocationList().Length ?? 0);
            public InputVector2 Value => ThrowOnRead ? throw new InvalidOperationException("value failed") : _value;

            public event Action Started
            {
                add { }
                remove { }
            }

            public event Action Performed
            {
                add { }
                remove { }
            }

            public event Action Canceled;
            public event Action<InputVector2> ValueChanged;

            public RecordingValueAction(string id)
            {
                Id = id;
            }

            public void SetValue(InputVector2 value)
            {
                _value = value;
                ValueChanged?.Invoke(value);

                if (value == InputVector2.Zero)
                {
                    Canceled?.Invoke();
                }
            }
        }

        private sealed class RecordingLifecycle : IUnityLifecycle
        {
            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;

            public event Action Updated;
            public int SubscriberCount => Updated?.GetInvocationList().Length ?? 0;
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action<bool> PauseChanged { add { } remove { } }
            public event Action LowMemory { add { } remove { } }
            public event Action Quitting { add { } remove { } }

            public void RaiseUpdated() => Updated?.Invoke();
        }

        private sealed class RecordingGameClock : IGameClock
        {
            public float DeltaTime { get; set; }
            public float UnscaledDeltaTime => DeltaTime;
            public float FixedDeltaTime => DeltaTime;
            public float TimeScale => IsPaused ? 0f : 1f;
            public float DesiredTimeScale => 1f;
            public bool IsPaused { get; set; }

            public event Action<float> TimeScaleChanged
            {
                add { }
                remove { }
            }

            public void SetTimeScale(float value)
            {
            }

            public IGamePauseHandle AcquirePause() =>
                throw new NotSupportedException();
        }
    }
}
