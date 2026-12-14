using System;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Menu
{
    public interface IMenuView : IPresenterView
    {
        event Action StartRequested;

        event Action SettingsRequested;

        event Action ShopRequested;

        void SetStartBusy(bool isBusy);

        void SetStartInteractable(bool isInteractable);

        void SetStartVisible(bool isVisible);

        void SetSettingsBusy(bool isBusy);

        void SetSettingsInteractable(bool isInteractable);

        void SetShopBusy(bool isBusy);

        void SetShopInteractable(bool isInteractable);
    }
}
