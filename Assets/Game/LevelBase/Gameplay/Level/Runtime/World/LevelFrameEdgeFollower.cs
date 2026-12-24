using UnityEngine;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class LevelFrameEdgeFollower : MonoBehaviour
    {
        public enum Edge
        {
            Bottom,
            Top,
        }

        [SerializeField] private Edge edge = Edge.Bottom;

        private LevelScreenFrame _frame;

        public void Follow(LevelScreenFrame frame) => _frame = frame;

        private void LateUpdate()
        {
            Camera world = Camera.main;
            var target = (RectTransform)transform;
            if (_frame == null || world == null || target.parent == null)
            {
                return;
            }

            Rect frame = _frame.Frame;
            Vector3 point = new Vector3(frame.center.x, edge == Edge.Bottom ? frame.yMin : frame.yMax, 0f);
            Canvas canvas = target.GetComponentInParent<Canvas>().rootCanvas;
            Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)target.parent,
                    world.WorldToScreenPoint(point), uiCamera, out Vector2 local))
            {
                return;
            }

            float pivot = edge == Edge.Bottom ? target.pivot.y : target.pivot.y - 1f;
            Vector3 position = target.localPosition;
            position.y = local.y + pivot * target.rect.height;
            target.localPosition = position;
        }
    }
}
