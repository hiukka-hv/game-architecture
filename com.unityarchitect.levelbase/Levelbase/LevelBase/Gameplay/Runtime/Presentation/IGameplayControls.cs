using System;

namespace Game.Gameplay
{
    /// <summary>
    /// The gameplay route's own actions, for a mode's HUD to offer as buttons: open the pause popup and return to the
    /// menu. One request runs at a time; a request while another runs is ignored. Resolve it from
    /// <see cref="LevelModeRoute.FindService{T}"/>. Main thread only.
    /// </summary>
    public interface IGameplayControls
    {
        /// <summary>False while the gameplay screen is inactive, or while a request runs.</summary>
        bool IsInteractable { get; }

        bool IsPausing { get; }

        bool IsReturningToMenu { get; }

        /// <summary>Raised when any of the states above changes.</summary>
        event Action StateChanged;

        void RequestPause();

        void RequestReturnToMenu();
    }
}
