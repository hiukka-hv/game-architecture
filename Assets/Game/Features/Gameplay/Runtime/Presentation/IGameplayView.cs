using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Gameplay
{
    public interface IGameplayView : IPresenterView
    {
        event Action ReturnToMenuRequested;

        Transform ContentRoot { get; }

        void SetReturnToMenuBusy(bool isBusy);

        void SetReturnToMenuInteractable(bool isInteractable);
    }
}
