using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Logging;

[assembly: InternalsVisibleTo("UnityArchitect.Game.Tests")]
[assembly: InternalsVisibleTo("UnityArchitect.Game.Template.Tests")]

namespace Game.Bootstrap
{
    internal sealed class UnityBootFailureHandler :
        IGameFlowFailureHandler
    {
        private readonly UnityApplicationContext _context;
        private readonly ITransitionService _transitionService;
        private readonly ILogService _logging;

        public UnityBootFailureHandler(
            UnityApplicationContext context,
            ITransitionService transitionService,
            ILogService logging)
        {
            _context = context
                ?? throw new ArgumentNullException(nameof(context));

            _transitionService = transitionService
                ?? throw new ArgumentNullException(
                    nameof(transitionService));

            _logging = logging
                ?.ForSource("Bootstrap")
                ?? throw new ArgumentNullException(nameof(logging));
        }

        public async UniTask HandleAsync(
            GameFlowFailure failure,
            CancellationToken cancellationToken = default)
        {
            if (failure == null)
            {
                throw new ArgumentNullException(nameof(failure));
            }

            if (failure.WillRetry || failure.WillContinue)
            {
                return;
            }

            if (!await TryCoverAsync(cancellationToken))
            {
                return;
            }

            await ShowFailureOverlayAsync(cancellationToken);
        }

        /// <summary>Covers the screen immediately; false when the caller canceled the failure handling.</summary>
        private async UniTask<bool> TryCoverAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _transitionService.CoverAsync(
                    0f,
                    cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception exception)
            {
                LogFailure(
                    "Startup transition failed while handling a boot failure.",
                    exception);
            }

            return true;
        }

        private async UniTask ShowFailureOverlayAsync(CancellationToken cancellationToken)
        {
            try
            {
                await UniTask.SwitchToMainThread(
                    cancellationToken);

                UnityBootFailureOverlay overlay =
                    _context.Host.GetComponent<
                        UnityBootFailureOverlay>();

                if (overlay == null)
                {
                    overlay =
                        _context.Host.AddComponent<
                            UnityBootFailureOverlay>();
                }

                overlay.Show(
                    "Unable to start the game. Please restart and try again.");
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                LogFailure(
                    "Startup failure overlay could not be shown.",
                    exception);
            }
        }

        private void LogFailure(
            string message,
            Exception exception)
        {
            try
            {
                _logging.Error(message, exception);
            }
            catch
            {
                Debug.LogException(exception);
            }
        }
    }

    [DisallowMultipleComponent]
    internal sealed class UnityBootFailureOverlay :
        MonoBehaviour
    {
        private const int WindowId = 18473;

        private string _message;
        private string _title = "Startup Error";
        private Action _retry;
        private bool _visible;
        private GUIStyle _windowStyle;
        private GUIStyle _messageStyle;
        private GUIStyle _buttonStyle;

        public void ShowRecoverable(string title, string message, Action retry)
        {
            Show(message);
            _title = title;
            _retry = retry ?? throw new ArgumentNullException(nameof(retry));
        }

        public void Hide()
        {
            _visible = false;
            _retry = null;
            enabled = false;
        }

        public void Show(
            string message)
        {
            _retry = null;
            _message = string.IsNullOrWhiteSpace(message)
                ? "Unable to start the game."
                : message;

            _visible = true;
            enabled = true;
        }

        private void Awake()
        {
            enabled = false;
        }

        private void OnGUI()
        {
            if (!_visible)
            {
                return;
            }

            EnsureStyles();

            GUI.depth = -10000;

            Color previousColor = GUI.color;
            GUI.color = new Color(0.035f, 0.055f, 0.11f, 1f);
            GUI.DrawTexture(
                new Rect(0f, 0f, Screen.width, Screen.height),
                Texture2D.whiteTexture);
            GUI.color = previousColor;

            float width = Mathf.Min(560f, Screen.width - 48f);
            float height = 240f;

            Rect windowRect =
                new Rect(
                    (Screen.width - width) * 0.5f,
                    (Screen.height - height) * 0.5f,
                    width,
                    height);

            GUI.ModalWindow(
                WindowId,
                windowRect,
                DrawWindow,
                _title,
                _windowStyle);
        }

        private void DrawWindow(
            int windowId)
        {
            GUILayout.Space(24f);

            GUILayout.Label(
                _message,
                _messageStyle,
                GUILayout.ExpandHeight(true));

            GUILayout.Space(20f);

            if (_retry != null &&
                GUILayout.Button("Try again", _buttonStyle, GUILayout.Height(48f)))
            {
                Action retry = _retry;
                Hide();
                retry();
                return;
            }

            if (GUILayout.Button(
                    "Quit",
                    _buttonStyle,
                    GUILayout.Height(48f)))
            {
                UnityEngine.Application.Quit();
            }

            GUILayout.Space(12f);
        }

        private void EnsureStyles()
        {
            if (_windowStyle != null)
            {
                return;
            }

            _windowStyle =
                new GUIStyle(GUI.skin.window)
                {
                    alignment = TextAnchor.UpperCenter,
                    fontSize = 24,
                    padding = new RectOffset(28, 28, 28, 28)
                };

            _messageStyle =
                new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 18,
                    wordWrap = true
                };

            _buttonStyle =
                new GUIStyle(GUI.skin.button)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 18
                };
        }
    }
}
