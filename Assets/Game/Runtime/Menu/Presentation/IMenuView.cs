using System;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Menu
{
    public interface IMenuView : IPresenterView
    {
        event Action SettingsRequested;

        void SetSettingsBusy(bool isBusy);

        void SetSettingsInteractable(bool isInteractable);
    }
}
