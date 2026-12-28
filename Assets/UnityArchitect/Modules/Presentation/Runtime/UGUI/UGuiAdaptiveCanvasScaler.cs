using System;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// Sets the canvas reference resolution to match the screen orientation.
    /// </summary>
    [AddComponentMenu(
        "Unity Architect/Presentation/Adaptive Canvas Scaler")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasScaler))]
    public sealed class UGuiAdaptiveCanvasScaler : MonoBehaviour
    {
        [SerializeField]
        private Vector2 landscapeReferenceResolution =
            new Vector2(1920f, 1080f);

        [SerializeField]
        private Vector2 portraitReferenceResolution =
            new Vector2(1080f, 1920f);

        private CanvasScaler _canvasScaler;
        private Vector2Int _lastScreenSize;
        private bool _hasSnapshot;

        public Vector2 LandscapeReferenceResolution =>
            landscapeReferenceResolution;

        public Vector2 PortraitReferenceResolution =>
            portraitReferenceResolution;

        public bool Refresh()
        {
            return Refresh(Screen.width, Screen.height);
        }

        internal bool Refresh(int width, int height)
        {
            // Unity reports an empty screen for a frame while the Game view or window changes size.
            return width > 0 && height > 0 && Apply(width, height);
        }

        public bool Apply(int width, int height)
        {
            ValidateScreenSize(width, height);
            ValidateReferenceResolution(landscapeReferenceResolution, nameof(landscapeReferenceResolution));
            ValidateReferenceResolution(portraitReferenceResolution, nameof(portraitReferenceResolution));

            EnsureCanvasScaler();

            Vector2Int screenSize = new Vector2Int(width, height);
            Vector2 referenceResolution = width >= height
                ? landscapeReferenceResolution
                : portraitReferenceResolution;

            bool changed =
                !_hasSnapshot ||
                _lastScreenSize != screenSize ||
                _canvasScaler.uiScaleMode !=
                CanvasScaler.ScaleMode.ScaleWithScreenSize ||
                _canvasScaler.screenMatchMode !=
                CanvasScaler.ScreenMatchMode.Expand ||
                _canvasScaler.referenceResolution != referenceResolution;

            if (!changed)
            {
                return false;
            }

            _canvasScaler.uiScaleMode =
                CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _canvasScaler.screenMatchMode =
                CanvasScaler.ScreenMatchMode.Expand;
            _canvasScaler.referenceResolution = referenceResolution;

            _lastScreenSize = screenSize;
            _hasSnapshot = true;
            return true;
        }

        private void Reset()
        {
            EnsureCanvasScaler();
            _hasSnapshot = false;
            Refresh();
        }

        private void OnEnable()
        {
            _hasSnapshot = false;
            Refresh();
        }

        private void OnValidate()
        {
            EnsureCanvasScaler();
            _hasSnapshot = false;
        }

        private void Update()
        {
            Refresh();
        }

        private void EnsureCanvasScaler()
        {
            if (_canvasScaler == null)
            {
                _canvasScaler = GetComponent<CanvasScaler>();
            }

            if (_canvasScaler == null)
            {
                throw new InvalidOperationException(
                    $"Adaptive scaler '{name}' requires a CanvasScaler.");
            }
        }

        private static void ValidateScreenSize(int width, int height)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(width),
                    "Adaptive canvas screen dimensions must be positive.");
            }
        }

        private static void ValidateReferenceResolution(Vector2 resolution, string fieldName)
        {
            if (float.IsNaN(resolution.x) ||
                float.IsInfinity(resolution.x) ||
                resolution.x <= 0f ||
                float.IsNaN(resolution.y) ||
                float.IsInfinity(resolution.y) ||
                resolution.y <= 0f)
            {
                throw new InvalidOperationException(
                    $"Adaptive canvas field '{fieldName}' must contain " +
                    "positive finite dimensions.");
            }
        }
    }
}
