using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.GameDebug
{
    /// <summary>
    /// Opens the Debug popup with a finger: any finger dragging down from the top edge pulls it down and it follows
    /// the finger; dragging its header up pushes it back. Put it on the canvas that holds the
    /// popup root, so the popup's <see cref="UnityUISlideNavigationTransition"/> finds it as its driver.
    /// <see cref="GameDebugInstaller"/> binds it, only when debug is allowed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameDebugPullDown : MonoBehaviour, IUINavigationTransitionDriver
    {
        // Where a drag closes a popup whose view names no header: its top strip, as a fraction of the screen.
        private const float HeaderStrip = 0.15f;

        [SerializeField] private string route = GameDebugRoutes.Debug;

        private readonly GameDebugPullGesture _gesture = new GameDebugPullGesture();
        private IUIPopupService _popups;
        private ILogService _log;
        private UniTaskCompletionSource<bool> _release;
        private int _touchId = -1;

        public bool IsDriving => _gesture.IsDragging;

        public bool IsClosing => !_gesture.IsDragging && _release != null;

        public float Progress => _gesture.Progress;

        internal void Bind(IUIPopupService popups, ILogService log)
        {
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _log = log;
            enabled = true;
        }

        internal void Unbind()
        {
            _popups = null;
            enabled = false;
            Release(false);
        }

        // A drag that ends closed keeps its answer until the popup is dismissed: a popup that finishes loading after
        // the finger lifted must not slide in first.
        public UniTask<bool> WaitForReleaseAsync(CancellationToken cancellationToken = default) =>
            _release == null ? UniTask.FromResult(true) : _release.Task.AttachExternalCancellation(cancellationToken);

        private void Awake() => enabled = _popups != null;

        private void Update()
        {
            if (_popups == null || !ReadPointer(out Vector2 position, out bool pressed))
            {
                if (_gesture.IsDragging)
                {
                    Finish();
                }

                _touchId = -1;
                return;
            }

            float y = 1f - position.y / Mathf.Max(1f, Screen.height);
            float time = Time.unscaledTime;
            if (!_gesture.IsDragging)
            {
                if (pressed && !_popups.IsNavigating && TryBegin(position, y, time))
                {
                    Begin();
                }

                return;
            }

            _gesture.Move(y, time);
        }

        private bool TryBegin(Vector2 position, float y, float time)
        {
            bool isOpen = IsOpen;
            return _gesture.TryBegin(y, isOpen, time, isOpen && IsOnHeader(position, y));
        }

        private bool IsOnHeader(Vector2 position, float y)
        {
            GameDebugView view = GetComponentInChildren<GameDebugView>();
            return view != null && view.HeaderBottom is float bottom ? position.y >= bottom : y <= HeaderStrip;
        }

        private bool IsOpen => string.Equals(_popups.CurrentRoute, route, StringComparison.Ordinal);

        private void Begin()
        {
            _release = new UniTaskCompletionSource<bool>();
            if (!IsOpen)
            {
                Run(_popups.PresentAsync(new UINavigationRequest(route), UIPopupPresentationMode.Enqueue,
                    destroyCancellationToken).AsUniTask());
            }
        }

        private void Finish()
        {
            bool open = _gesture.End();
            _touchId = -1;
            UniTaskCompletionSource<bool> release = _release;
            release?.TrySetResult(open);
            if (open)
            {
                _release = null;
            }
            else
            {
                Run(DismissAsync(release));
            }
        }

        private async UniTask DismissAsync(UniTaskCompletionSource<bool> release)
        {
            try
            {
                await UniTask.WaitUntil(() => _popups == null || !_popups.IsNavigating,
                    cancellationToken: destroyCancellationToken);
                if (_popups != null && IsOpen)
                {
                    await _popups.DismissAsync(route, destroyCancellationToken);
                }
            }
            finally
            {
                if (ReferenceEquals(_release, release))
                {
                    _release = null;
                }
            }
        }

        private void Release(bool open)
        {
            UniTaskCompletionSource<bool> release = _release;
            _release = null;
            release?.TrySetResult(open);
        }

        private void Run(UniTask task) => RunAsync(task).Forget();

        private async UniTaskVoid RunAsync(UniTask task)
        {
            try
            {
                await task;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                _log?.Error("Debug popup gesture failed.", exception);
            }
        }

        // Any finger may start the drag; the same finger moves it until it lifts. The mouse stands in for the
        // Editor and desktop.
        private bool ReadPointer(out Vector2 position, out bool pressed)
        {
            position = default;
            pressed = false;
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen != null)
            {
                foreach (var touch in touchscreen.touches)
                {
                    int id = touch.touchId.ReadValue();
                    bool down = touch.press.isPressed;
                    if (!down || (_touchId >= 0 && id != _touchId))
                    {
                        continue;
                    }

                    if (_touchId < 0 && !touch.press.wasPressedThisFrame)
                    {
                        continue;
                    }

                    position = touch.position.ReadValue();
                    pressed = _touchId < 0;
                    _touchId = id;
                    return true;
                }

                if (_touchId >= 0)
                {
                    return false;
                }
            }

            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.isPressed)
            {
                return false;
            }

            position = mouse.position.ReadValue();
            pressed = mouse.leftButton.wasPressedThisFrame;
            return true;
        }
    }

    public static class GameDebugRoutes
    {
        public const string Debug = "debug";
    }
}
