using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Tutorial;
using UnityArchitect.Systems.UINavigation;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Closes the scene's open and queued popups before a tutorial step shows, so the overlay and a popup never fight
    /// for the screen. A popup on top that the tutorial keeps stays, with what is under it. A popup still opening is
    /// closed once it is open, and one that is buying or showing an ad is waited for, so no payment is lost. A popup
    /// opened after the step shows is left alone. Lives with the scene. Main thread only.
    /// </summary>
    internal sealed class TutorialPopupGate : ITutorialStepGate, ISceneServiceLifetime
    {
        // A finished payment still has to reach the popup that asked for it, which then closes itself.
        private const float PaymentSettleSeconds = 0.5f;

        private readonly ITutorialService _tutorials;
        private readonly IUIPopupService _popups;
        private readonly IIAPService _iap;
        private readonly IAdvertisingService _advertising;
        private readonly ILogService _log;
        private readonly Func<float> _now;
        private CancellationTokenSource _lifetime;
        private float _payingUntil = float.MinValue;
        private bool _closing;
        private TutorialStep _failedStep;

        /// <param name="tutorials">Null in a project without tutorials: the gate then does nothing.</param>
        internal TutorialPopupGate(ITutorialService tutorials, IUIPopupService popups, IIAPService iap = null,
            IAdvertisingService advertising = null, ILogService log = null, Func<float> now = null)
        {
            _tutorials = tutorials;
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _iap = iap;
            _advertising = advertising;
            _log = log;
            _now = now ?? (() => Time.realtimeSinceStartup);
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _lifetime ??= new CancellationTokenSource();
            _tutorials?.AddStepGate(this);
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            _tutorials?.RemoveStepGate(this);
            _lifetime?.Cancel();
            _lifetime?.Dispose();
            _lifetime = null;
            return UniTask.CompletedTask;
        }

        public bool CanShow(TutorialDefinition tutorial, TutorialStep step)
        {
            if (_closing || _popups.IsNavigating)
            {
                return false;
            }

            string top = _popups.CurrentRoute;
            bool clear = top == null ? _popups.QueuedCount == 0 : tutorial.KeptPopups.Contains(top);
            // A popup that cannot be closed must not hold the tutorial for ever.
            if (clear || _failedStep == step)
            {
                return true;
            }

            if (IsPaying())
            {
                return false;
            }

            _ = CloseAsync(tutorial.KeptPopups.Count > 0 ? top : null, step);
            return false;
        }

        private bool IsPaying()
        {
            if (_iap?.Current.ActivePurchaseProductIds.Count > 0 || _advertising?.Current.IsFullScreenShowing == true)
            {
                _payingUntil = _now() + PaymentSettleSeconds;
            }

            return _now() < _payingUntil;
        }

        // One popup at a time while a kept one may be under it, asked again next tick; without a route, every popup.
        private async Task CloseAsync(string route, TutorialStep step)
        {
            CancellationToken token = _lifetime?.Token ?? CancellationToken.None;
            _closing = true;
            try
            {
                if (route != null)
                {
                    await _popups.DismissAsync(route, token);
                }
                else
                {
                    await _popups.DismissAllAsync(true, token);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _failedStep = step;
                _log?.Error("Closing the popups in the way of a tutorial failed.", exception);
            }
            finally
            {
                _closing = false;
            }
        }
    }
}
