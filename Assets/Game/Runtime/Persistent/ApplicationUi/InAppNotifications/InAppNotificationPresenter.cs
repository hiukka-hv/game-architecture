using System;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    internal sealed class InAppNotificationPresenter :
        Presenter<InAppNotificationView>
    {
        private readonly InAppNotificationService _service;
        private readonly InAppNotificationView _toastView;

        public InAppNotificationPresenter(
            InAppNotificationView bannerView,
            InAppNotificationView toastView,
            InAppNotificationService service)
            : base(bannerView)
        {
            _toastView = toastView
                ?? throw new ArgumentNullException(nameof(toastView));
            _service = service
                ?? throw new ArgumentNullException(nameof(service));
        }

        protected override void OnInitialize()
        {
            View.ValidateConfiguration();
            _toastView.ValidateConfiguration();
            View.Hide();
            _toastView.Hide();
        }

        protected override void OnActivate()
        {
            _service.Changed += Render;
            Render();
        }

        protected override void OnDeactivate()
        {
            _service.Changed -= Render;
            View.Hide();
            _toastView.Hide();
        }

        protected override void OnDispose()
        {
            _service.Changed -= Render;
            View.Hide();
            _toastView.Hide();
        }

        private void Render()
        {
            Render(View, _service.CurrentBanner);
            Render(_toastView, _service.CurrentToast);
        }

        private static void Render(
            InAppNotificationView view,
            InAppNotificationRequest request)
        {
            if (request == null)
            {
                view.Hide();
                return;
            }

            view.Show(request);
        }
    }
}
