using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.UI;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// Plays a sensory feedback cue when its button is clicked.
    /// </summary>
    [MovedFrom(
        true,
        sourceNamespace: "UnityArchitect.Platforms.Unity.UGUI.Presentation",
        sourceAssembly: "UnityArchitect.Platforms.Unity.UGUI.Presentation",
        sourceClassName: "UGuiButtonFeedback")]
    [AddComponentMenu(
        "Unity Architect/Presentation/UGUI/Button Sensory Feedback")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class UGuiButtonSensoryFeedback :
        MonoBehaviour,
        IUiScopeParticipant
    {
        private const int SensoryFeedbackOrder = 200;

        [SerializeField]
        private Button target;

        [SerializeField]
        [FormerlySerializedAs("cue")]
        private UiSensoryFeedbackCue activationCue =
            UiSensoryFeedbackCue.Confirm;

        private IUiSensoryFeedbackService _sensoryFeedback;
        private ILogService _log;
        private CancellationTokenSource _enterCancellation;
        private bool _initialized;
        private bool _entered;
        private bool _disposed;

        public Button Target => target;

        public UiSensoryFeedbackCue ActivationCue => activationCue;

        public bool IsInitialized => _initialized;

        public bool IsEntered => _entered;

        public int Order => SensoryFeedbackOrder;

        public void Initialize(IServiceProvider serviceProvider)
        {
            ThrowIfDisposed();

            if (_initialized)
            {
                return;
            }

            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            EnsureTarget();
            _sensoryFeedback = activationCue == UiSensoryFeedbackCue.None
                ? null
                : serviceProvider.GetRequiredService<
                    IUiSensoryFeedbackService>();
            _log = serviceProvider.GetService(typeof(ILogService)) as ILogService;
            _initialized = true;
        }

        public void Enter()
        {
            ThrowIfDisposed();

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    $"Button sensory feedback '{name}' must be initialized " +
                    "before entering.");
            }

            if (_entered)
            {
                return;
            }

            _enterCancellation = new CancellationTokenSource();
            target.onClick.AddListener(OnClicked);
            _entered = true;
        }

        public void Exit()
        {
            if (_disposed || !_entered)
            {
                return;
            }

            target.onClick.RemoveListener(OnClicked);
            CancellationTokenSource cancellation = _enterCancellation;
            _enterCancellation = null;
            _entered = false;
            cancellation?.Cancel();
            cancellation?.Dispose();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Exit();
            _sensoryFeedback = null;
            _log = null;
            _initialized = false;
            _disposed = true;
        }

        private void Reset()
        {
            target = GetComponent<Button>();
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private async void OnClicked()
        {
            IUiSensoryFeedbackService sensoryFeedback = _sensoryFeedback;
            CancellationTokenSource cancellation = _enterCancellation;
            if (!_entered ||
                sensoryFeedback == null ||
                activationCue == UiSensoryFeedbackCue.None ||
                cancellation == null)
            {
                return;
            }

            try
            {
                await sensoryFeedback.PlayAsync(activationCue, cancellation.Token);
            }
            catch (OperationCanceledException)
                when (cancellation.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                ReportFailure(exception);
            }
        }

        // Feedback is optional polish: a failing service is reported, never allowed to break the click.
        private void ReportFailure(Exception exception)
        {
            ILogService log = _log;
            if (log != null)
            {
                log.Log(LogLevel.Error, $"Sensory feedback '{activationCue}' failed on '{name}'.", exception);
                return;
            }

            Debug.LogException(exception, this);
        }

        private void EnsureTarget()
        {
            if (target == null)
            {
                target = GetComponent<Button>();
            }

            if (target == null)
            {
                throw new InvalidOperationException(
                    $"Button sensory feedback '{name}' requires a Button " +
                    "target.");
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(name);
            }
        }
    }
}
