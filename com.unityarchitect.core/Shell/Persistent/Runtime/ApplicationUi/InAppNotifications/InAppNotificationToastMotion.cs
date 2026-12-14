using UnityEngine;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    public sealed class InAppNotificationToastMotion :
        InAppNotificationMotion
    {
        [Header("Toast Motion")]
        [SerializeField]
        private Vector2 enterOffset;

        [SerializeField]
        private Vector2 exitOffset;

        [SerializeField]
        private AnimationCurve enterEasing;

        [SerializeField]
        private AnimationCurve exitEasing;

        protected override Vector2 EnterOffset => enterOffset;
        protected override Vector2 ExitOffset => exitOffset;

        protected override float EvaluateEnter(float progress) =>
            enterEasing.Evaluate(progress);

        protected override float EvaluateExit(float progress) =>
            exitEasing.Evaluate(progress);

        protected override void ValidateMotionConfiguration()
        {
            ValidateCurve(enterEasing, "Toast enter motion");
            ValidateCurve(exitEasing, "Toast exit motion");
        }
    }
}
