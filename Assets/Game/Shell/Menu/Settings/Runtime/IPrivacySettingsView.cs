using System;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Settings
{
    public interface IPrivacySettingsView : IPresenterView
    {
        event Action ManageRequested;

        void SetVisible(bool isVisible);

        void SetBusy(bool isBusy);
    }
}
