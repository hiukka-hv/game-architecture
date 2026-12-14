using System;
using UnityArchitect.Systems.Presentation;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// The pause and return-to-menu buttons of a mode's HUD, wired to <see cref="IGameplayControls"/>. Either button
    /// may be left empty when the HUD does not offer it. Main thread only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameplayControlButtons : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("An IActionButtonView, or empty when the HUD has no pause button.")]
        private MonoBehaviour pauseButton;

        [SerializeField]
        [Tooltip("An IActionButtonView, or empty when the HUD has no return-to-menu button.")]
        private MonoBehaviour returnToMenuButton;

        private IGameplayControls _controls;
        private IActionButtonView _pause;
        private IActionButtonView _returnToMenu;

        /// <summary>Starts sending clicks to <paramref name="controls"/> and showing its state.</summary>
        public void Bind(IGameplayControls controls)
        {
            Unbind();
            _controls = controls ?? throw new ArgumentNullException(nameof(controls));
            _pause = Resolve(pauseButton, nameof(pauseButton));
            _returnToMenu = Resolve(returnToMenuButton, nameof(returnToMenuButton));
            if (_pause != null)
            {
                _pause.Clicked += _controls.RequestPause;
            }

            if (_returnToMenu != null)
            {
                _returnToMenu.Clicked += _controls.RequestReturnToMenu;
            }

            _controls.StateChanged += Refresh;
            Refresh();
        }

        public void Unbind()
        {
            if (_controls == null)
            {
                return;
            }

            if (_pause != null)
            {
                _pause.Clicked -= _controls.RequestPause;
            }

            if (_returnToMenu != null)
            {
                _returnToMenu.Clicked -= _controls.RequestReturnToMenu;
            }

            _controls.StateChanged -= Refresh;
            _controls = null;
            _pause?.SetBusy(false);
            _returnToMenu?.SetBusy(false);
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Refresh()
        {
            if (_controls == null)
            {
                return;
            }

            _pause?.SetBusy(_controls.IsPausing);
            _pause?.SetInteractable(_controls.IsInteractable);
            _returnToMenu?.SetBusy(_controls.IsReturningToMenu);
            _returnToMenu?.SetInteractable(_controls.IsInteractable);
        }

        private IActionButtonView Resolve(MonoBehaviour value, string fieldName)
        {
            if (value == null)
            {
                return null;
            }

            return value as IActionButtonView ?? throw new InvalidOperationException(
                $"'{name}' field '{fieldName}' must implement {nameof(IActionButtonView)}.");
        }
    }
}
