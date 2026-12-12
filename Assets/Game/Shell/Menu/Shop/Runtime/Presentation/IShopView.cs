using System;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Shop
{
    public interface IShopView : IPresenterView
    {
        event Action PurchaseRequested;
        event Action RestoreRequested;
        event Action CloseRequested;

        void SetProductTitle(string value);

        void SetProductDescription(string value);

        void SetPrice(string value);

        void SetStatus(string value);

        void SetPurchaseBusy(bool isBusy);

        void SetRestoreBusy(bool isBusy);

        void SetCloseBusy(bool isBusy);

        void SetPurchaseInteractable(bool isInteractable);

        void SetRestoreInteractable(bool isInteractable);

        void SetCloseInteractable(bool isInteractable);
    }
}
