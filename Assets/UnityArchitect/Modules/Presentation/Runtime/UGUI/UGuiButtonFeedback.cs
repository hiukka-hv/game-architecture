using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    [AddComponentMenu("Unity Architect/Presentation/Button Feedback")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class UGuiButtonFeedback :
        MonoBehaviour,
        IUiScopeParticipant
    {
        private const int SensoryFeedbackOrder = 200;

        [SerializeField]
        private Button target;

        [SerializeField]
        private UiFeedbackCue cue = UiFeedbackCue.Confirm;

        private IUiFeedbackService _feedback;
        private CancellationTokenSource _enterCancellation;
        private bool _initialized;
        private bool _entered;
        private bool _disposed;

        public Button Target => target;

        public UiFeedbackCue Cue => cue;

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
            _feedback = cue == UiFeedbackCue.None
                ? null
                : serviceProvider.GetRequiredService<IUiFeedbackService>();
            _initialized = true;
        }

        public void Enter()
        {
            ThrowIfDisposed();

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    $"Button feedback '{name}' must be initialized before " +
                    "entering.");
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
            _feedback = null;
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
            IUiFeedbackService feedback = _feedback;
            CancellationTokenSource cancellation = _enterCancellation;
            if (!_entered ||
                feedback == null ||
                cue == UiFeedbackCue.None ||
                cancellation == null)
            {
                return;
            }

            try
            {
                await feedback.PlayAsync(cue, cancellation.Token);
            }
            catch (OperationCanceledException)
                when (cancellation.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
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
                    $"Button feedback '{name}' requires a Button target.");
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
