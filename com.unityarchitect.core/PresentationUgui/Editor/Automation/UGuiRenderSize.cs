using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor
{
    [Serializable]
    internal sealed class UGuiRenderSize
    {
        [SerializeField]
        private string label;
        [SerializeField]
        private int width;
        [SerializeField]
        private int height;
        [SerializeField]
        private int safeTop;
        [SerializeField]
        private int safeBottom;
        [SerializeField]
        private int safeLeft;
        [SerializeField]
        private int safeRight;

        public UGuiRenderSize(string label, int width, int height, int safeTop = 0, int safeBottom = 0)
        {
            this.label = label;
            this.width = width;
            this.height = height;
            this.safeTop = safeTop;
            this.safeBottom = safeBottom;
        }

        public string Label => label;
        public int Width => width;
        public int Height => height;
        public int SafeTop => safeTop;
        public int SafeBottom => safeBottom;
        public int SafeLeft => safeLeft;
        public int SafeRight => safeRight;

        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(label) || label.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
            {
                return "Every size needs a label usable as a file name.";
            }

            if (width < 16 || height < 16 || width > 4096 || height > 4096)
            {
                return $"Size '{label}' must be between 16 and 4096 pixels on each side.";
            }

            if (safeTop < 0 || safeBottom < 0 || safeLeft < 0 || safeRight < 0 ||
                safeTop + safeBottom >= height || safeLeft + safeRight >= width)
            {
                return $"Size '{label}' has a safe area outside the screen.";
            }

            return null;
        }
    }
}
