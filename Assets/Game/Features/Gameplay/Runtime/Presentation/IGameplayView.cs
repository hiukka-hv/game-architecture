using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Gameplay
{
    public interface IGameplayView : IPresenterView
    {
        event Action ReturnToMenuRequested;
        event Action PauseRequested;

        Transform ContentRoot { get; }

        void SetReturnToMenuBusy(bool isBusy);

        void SetReturnToMenuInteractable(bool isInteractable);

        void SetPauseBusy(bool isBusy);

        void SetPauseInteractable(bool isInteractable);

        void SetTimerText(string value);

        void SetObjectiveText(string value);

        /// <summary>Shows or hides the screen's own controls and texts, for modes that draw their own HUD.</summary>
        void SetHudVisible(bool isVisible);
    }
}
