using System;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Menu
{
    public interface IMenuView : IPresenterView
    {
        event Action StartRequested;

        event Action SettingsRequested;

        void SetStartBusy(bool isBusy);

        void SetStartInteractable(bool isInteractable);

        void SetSettingsBusy(bool isBusy);

        void SetSettingsInteractable(bool isInteractable);
    }
}
