using System;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Settings
{
    public interface IAccountSettingsView : IPresenterView
    {
        event Action OpenRequested;
        event Action BackRequested;
        event Action SignOutRequested;
        event Action<string> SignInRequested;
        event Action<string> CloudActionRequested;
        void SetProgress(string local, string cloud, string confirmation, bool isConfirmationVisible);
        void SetProvidersVisible(bool isVisible);
        void SetCloudAction(string id, string label, bool isVisible, bool isInteractable);
        void SetPanelOpen(bool isOpen);
        void SetStatus(string value);
        void SetSignOut(string label, bool isInteractable);
        void ClearProviders();
        void SetProvider(string id, string label, bool isInteractable);
    }
}
