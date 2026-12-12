using System;

namespace Game.GameDebug
{
    /// <summary>
    /// The finger logic of the Debug sheet, in screen fractions measured from the top (0 top, 1 bottom). Closed, a
    /// drag that starts in the top strip pulls the sheet down; open, a drag that starts in the top or bottom strip
    /// pushes it up. On release the sheet stays open past <see cref="OpenThreshold"/> unless flicked back.
    /// </summary>
    public sealed class GameDebugPullGesture
    {
        public const float EdgeStrip = 0.08f;
        public const float OpenStrip = 0.15f;
        public const float OpenThreshold = 0.3f;
        public const float FlickSpeed = 1.5f;

        private float _startY;
        private bool _startedOpen;
        private float _lastY;
        private float _lastTime;
        private float _speed;

        public bool IsDragging { get; private set; }

        /// <summary>0 hidden, 1 fully shown.</summary>
        public float Progress { get; private set; }

        public bool TryBegin(float y, bool isOpen, float time)
        {
            bool inStrip = isOpen ? y <= OpenStrip || y >= 1f - EdgeStrip : y <= EdgeStrip;
            if (IsDragging || !inStrip)
            {
                return false;
            }

            IsDragging = true;
            _startedOpen = isOpen;
            _startY = _lastY = y;
            _lastTime = time;
            _speed = 0f;
            Progress = isOpen ? 1f : 0f;
            return true;
        }

        public void Move(float y, float time)
        {
            if (!IsDragging)
            {
                return;
            }

            float elapsed = time - _lastTime;
            if (elapsed > 0f)
            {
                _speed = (y - _lastY) / elapsed;
            }

            _lastY = y;
            _lastTime = time;
            float moved = y - _startY;
            Progress = Clamp01(_startedOpen ? 1f + moved : moved);
        }

        /// <summary>Ends the drag; true means the sheet stays open.</summary>
        public bool End()
        {
            IsDragging = false;
            bool open = _speed >= FlickSpeed || (_speed > -FlickSpeed && Progress >= (_startedOpen ? 1f - OpenThreshold
                : OpenThreshold));
            Progress = open ? 1f : 0f;
            return open;
        }

        private static float Clamp01(float value) => Math.Max(0f, Math.Min(1f, value));
    }
}
