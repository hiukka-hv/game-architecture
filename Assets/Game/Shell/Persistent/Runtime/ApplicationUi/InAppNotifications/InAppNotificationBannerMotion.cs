using UnityEngine;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    public sealed class InAppNotificationBannerMotion :
        InAppNotificationMotion
    {
        [Header("Banner Motion")]
        [SerializeField]
        private Vector2 enterOffset;

        [SerializeField]
        private Vector2 exitOffset;

        [SerializeField]
        private AnimationCurve easing;

        protected override Vector2 EnterOffset => enterOffset;
        protected override Vector2 ExitOffset => exitOffset;

        protected override float EvaluateEnter(float progress) =>
            easing.Evaluate(progress);

        protected override float EvaluateExit(float progress) =>
            easing.Evaluate(progress);

        protected override void ValidateMotionConfiguration()
        {
            ValidateCurve(easing, "Banner motion");
        }
    }
}
