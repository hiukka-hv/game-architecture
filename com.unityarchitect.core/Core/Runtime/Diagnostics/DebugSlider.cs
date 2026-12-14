using System;

namespace UnityArchitect.Core.Diagnostics
{
    /// <summary>Edits a number between finite bounds; values written through it are clamped to the bounds.</summary>
    public sealed class DebugSlider : DebugControl
    {
        private readonly Func<float> _getValue;
        private readonly Action<float> _setValue;

        public float Minimum { get; }

        public float Maximum { get; }

        public DebugSlider(string label, float minimum, float maximum, Func<float> getValue, Action<float> setValue)
            : base(label)
        {
            if (!float.IsFinite(minimum))
            {
                throw new ArgumentOutOfRangeException(nameof(minimum), "Slider minimum must be finite.");
            }

            if (!float.IsFinite(maximum))
            {
                throw new ArgumentOutOfRangeException(nameof(maximum), "Slider maximum must be finite.");
            }

            if (maximum <= minimum)
            {
                throw new ArgumentOutOfRangeException(nameof(maximum), "Slider maximum must be greater than minimum.");
            }

            Minimum = minimum;
            Maximum = maximum;
            _getValue = getValue ?? throw new ArgumentNullException(nameof(getValue));
            _setValue = setValue ?? throw new ArgumentNullException(nameof(setValue));
        }

        public float GetValue() => _getValue();

        public void SetValue(float value)
        {
            if (!float.IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Slider value must be finite.");
            }

            _setValue(Math.Max(Minimum, Math.Min(Maximum, value)));
        }
    }
}
