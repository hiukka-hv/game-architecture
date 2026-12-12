using System;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// Makes a world-space level play the same on every screen. The level is authored inside a design frame
    /// (<see cref="designSize"/>, 1080x1920 portrait at orthographic size 5 by default) centred on this transform.
    /// The main camera grows until the whole frame fits inside the safe area and is centred on it when there is room
    /// to spare, so longer phones and tablets only see more background around an identical play area. Raises
    /// <see cref="Fitted"/> after each change so a level can stretch its background to <see cref="View"/>. Rechecks
    /// the screen every frame and refits only when it changed; gives the shell camera its size and position back
    /// when disabled. Main thread only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelScreenFrame : MonoBehaviour
    {
        [Tooltip("Design frame in world units: 5.625 by 10 is a 1080x1920 screen at orthographic size 5.")]
        [SerializeField] private Vector2 designSize = new Vector2(5.625f, 10f);

        [Header("Scene view guides")]
        [SerializeField] private Color frameColor = Color.white;
        [Tooltip("What a 19.5:9 phone and a 4:3 tablet see around the frame.")]
        [SerializeField] private Color deviceColor = Color.gray;
        [Tooltip("What the camera shows right now, in Play Mode.")]
        [SerializeField] private Color viewColor = Color.yellow;

        private Camera _camera;
        private float _cameraSize;
        private Vector3 _cameraPosition;
        private Rect _lastSafe;
        private Vector2Int _lastScreen;

        /// <summary>Raised after the camera was refitted; <see cref="View"/> holds the new visible area.</summary>
        public event Action Fitted;

        public Vector2 DesignSize => designSize;

        /// <summary>The design frame in world space.</summary>
        public Rect Frame => new Rect((Vector2)transform.position - designSize * 0.5f, designSize);

        /// <summary>What the camera shows, in world space; empty before the first fit.</summary>
        public Rect View { get; private set; }

        /// <summary>
        /// The orthographic half height and the camera centre height that show <paramref name="frame"/> whole inside
        /// <paramref name="safe"/> of a <paramref name="screen"/>-pixel screen, centred on the frame when possible.
        /// </summary>
        public static Vector2 Fit(Rect frame, Vector2Int screen, Rect safe)
        {
            float aspect = (float)screen.x / screen.y;
            float insetTop = (screen.y - safe.yMax) / screen.y;
            float insetBottom = safe.yMin / screen.y;
            float usable = Mathf.Max(0.1f, 1f - insetTop - insetBottom);
            float half = Mathf.Max(frame.height * 0.5f / usable, frame.width * 0.5f / aspect);
            float view = half * 2f;
            float lowest = frame.yMax - half + insetTop * view;
            float highest = frame.yMin + half - insetBottom * view;
            return new Vector2(half, Mathf.Clamp(frame.center.y, lowest, highest));
        }

        private void OnEnable()
        {
            _lastScreen = Vector2Int.zero;
        }

        // The camera belongs to the application shell and outlives the level.
        private void OnDisable()
        {
            if (_camera != null)
            {
                _camera.orthographicSize = _cameraSize;
                _camera.transform.position = _cameraPosition;
                _camera = null;
            }

            View = default;
        }

        private void LateUpdate()
        {
            if (_camera == null)
            {
                _camera = Camera.main;
                if (_camera == null)
                {
                    return;
                }

                _cameraSize = _camera.orthographicSize;
                _cameraPosition = _camera.transform.position;
            }

            var screen = new Vector2Int(_camera.pixelWidth, _camera.pixelHeight);
            Rect safe = SafeArea(screen);
            if (screen == _lastScreen && safe == _lastSafe)
            {
                return;
            }

            _lastScreen = screen;
            _lastSafe = safe;
            Rect frame = Frame;
            Vector2 fit = Fit(frame, screen, safe);
            _camera.orthographicSize = fit.x;
            _camera.transform.position = new Vector3(frame.center.x, fit.y, _camera.transform.position.z);
            float halfWidth = fit.x * _camera.aspect;
            View = new Rect(frame.center.x - halfWidth, fit.y - fit.x, halfWidth * 2f, fit.x * 2f);
            Fitted?.Invoke();
        }

        // A camera drawing into a texture (a capture) has no device safe area.
        private Rect SafeArea(Vector2Int screen)
        {
            if (_camera.targetTexture != null || Screen.width != screen.x || Screen.height != screen.y)
            {
                return new Rect(0f, 0f, screen.x, screen.y);
            }

            return Screen.safeArea;
        }

        private void OnDrawGizmos()
        {
            Vector3 centre = transform.position;
            Gizmos.color = frameColor;
            Gizmos.DrawWireCube(centre, designSize);
            Gizmos.color = deviceColor;
            Gizmos.DrawWireCube(centre, new Vector3(designSize.x, designSize.x * 19.5f / 9f, 0f));
            Gizmos.DrawWireCube(centre, new Vector3(designSize.y * 0.75f, designSize.y, 0f));
            if (View.width > 0f)
            {
                Gizmos.color = viewColor;
                Gizmos.DrawWireCube(View.center, View.size);
            }
        }
    }
}
