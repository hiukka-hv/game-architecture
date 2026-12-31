using System;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Settings
{
    public interface IRestorePurchasesView : IPresenterView
    {
        event Action RestoreRequested;

        void SetVisible(bool isVisible);

        void SetBusy(bool isBusy);
    }
}
