using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Core.Diagnostics
{
    public interface IDebugPageProvider
    {
        string Id { get; }

        string DisplayName { get; }

        int Order { get; }

        DebugPage CreatePage();
    }

    public sealed class DebugPage
    {
        public string Id { get; }

        public string DisplayName { get; }

        public IReadOnlyList<DebugControl> Controls { get; }
        private readonly Func<CancellationToken, Task> _open;

        public Task OpenAsync(CancellationToken token) => _open?.Invoke(token) ?? Task.CompletedTask;

        public DebugPage(
            string id,
            string displayName,
            IReadOnlyList<DebugControl> controls,
            Func<CancellationToken, Task> open = null)
        {
            _open = open;
            Id = RequireText(id, nameof(id));
            DisplayName = RequireText(displayName, nameof(displayName));

            if (controls == null)
            {
                throw new ArgumentNullException(nameof(controls));
            }

            DebugControl[] controlSnapshot =
                new DebugControl[controls.Count];

            for (int index = 0; index < controls.Count; index++)
            {
                controlSnapshot[index] =
                    controls[index]
                    ?? throw new ArgumentException(
                        $"Debug control at index {index} is null.",
                        nameof(controls));
            }

            Controls = Array.AsReadOnly(controlSnapshot);
        }

        internal static string RequireText(
            string value,
            string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "Value cannot be empty.",
                    parameterName);
            }

            return value.Trim();
        }
    }

    public abstract class DebugControl
    {
        public string Label { get; }
        public Func<bool> VisibleWhen { get; internal set; }

        protected DebugControl(
            string label)
        {
            Label = DebugPage.RequireText(
                label,
                nameof(label));
        }
    }

    public sealed class DebugHeader : DebugControl
    {
        public DebugHeader(string label) : base(label)
        {
        }
    }

    public sealed class DebugValue : DebugControl
    {
        private readonly Func<string> _value;

        public DebugValue(
            string label,
            Func<string> value)
            : base(label)
        {
            _value = value
                ?? throw new ArgumentNullException(nameof(value));
        }

        public string GetValue()
        {
            return _value() ?? string.Empty;
        }
    }

    public sealed class DebugButton : DebugControl
    {
        private readonly Func<CancellationToken, Task> _action;

        public bool IsDestructive { get; }

        public DebugButton(
            string label,
            Func<CancellationToken, Task> action,
            bool isDestructive = false)
            : base(label)
        {
            _action = action
                ?? throw new ArgumentNullException(nameof(action));

            IsDestructive = isDestructive;
        }

        public Task ExecuteAsync(
            CancellationToken cancellationToken = default)
        {
            return _action(cancellationToken)
                   ?? throw new InvalidOperationException(
                       $"Debug action '{Label}' returned null.");
        }
    }

    public sealed class DebugToggle : DebugControl
    {
        private readonly Func<bool> _getValue;
        private readonly Func<bool, CancellationToken, Task> _setValue;

        public DebugToggle(
            string label,
            Func<bool> getValue,
            Func<bool, CancellationToken, Task> setValue)
            : base(label)
        {
            _getValue = getValue
                ?? throw new ArgumentNullException(nameof(getValue));

            _setValue = setValue
                ?? throw new ArgumentNullException(nameof(setValue));
        }

        public bool GetValue() => _getValue();

        public Task SetValueAsync(
            bool value,
            CancellationToken cancellationToken = default)
        {
            return _setValue(value, cancellationToken)
                   ?? throw new InvalidOperationException(
                       $"Debug toggle '{Label}' returned null.");
        }
    }

    public sealed class DebugSlider : DebugControl
    {
        private readonly Func<float> _getValue;
        private readonly Action<float> _setValue;

        public float Minimum { get; }

        public float Maximum { get; }

        public DebugSlider(
            string label,
            float minimum,
            float maximum,
            Func<float> getValue,
            Action<float> setValue)
            : base(label)
        {
            if (!float.IsFinite(minimum))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(minimum),
                    "Slider minimum must be finite.");
            }

            if (!float.IsFinite(maximum))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximum),
                    "Slider maximum must be finite.");
            }

            if (maximum <= minimum)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximum),
                    "Slider maximum must be greater than minimum.");
            }

            Minimum = minimum;
            Maximum = maximum;
            _getValue = getValue
                ?? throw new ArgumentNullException(nameof(getValue));
            _setValue = setValue
                ?? throw new ArgumentNullException(nameof(setValue));
        }

        public float GetValue() => _getValue();

        public void SetValue(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "Slider value must be finite.");
            }

            _setValue(Math.Max(Minimum, Math.Min(Maximum, value)));
        }
    }

    public sealed class DebugTextField : DebugControl
    {
        private readonly Func<string> _getValue;
        private readonly Action<string> _setValue;

        public string Placeholder { get; }

        public DebugTextField(
            string label,
            Func<string> getValue,
            Action<string> setValue,
            string placeholder = "")
            : base(label)
        {
            _getValue = getValue
                ?? throw new ArgumentNullException(nameof(getValue));
            _setValue = setValue
                ?? throw new ArgumentNullException(nameof(setValue));
            Placeholder = placeholder ?? string.Empty;
        }

        public string GetValue() => _getValue() ?? string.Empty;

        public void SetValue(string value)
        {
            _setValue(value ?? string.Empty);
        }
    }

    public sealed class DebugPageBuilder
    {
        private readonly string _id;
        private readonly string _displayName;
        private Func<CancellationToken, Task> _open;
        private readonly List<DebugControl> _controls =
            new List<DebugControl>();

        public DebugPageBuilder(string id, string displayName)
        {
            _id = id;
            _displayName = displayName;
        }

        public DebugPageBuilder Header(string label)
        {
            _controls.Add(new DebugHeader(label));
            return this;
        }

        public DebugPageBuilder Value(string label, Func<string> value)
        {
            _controls.Add(new DebugValue(label, value));
            return this;
        }

        public DebugPageBuilder Button(
            string label,
            Func<CancellationToken, Task> action,
            bool destructive = false)
        {
            _controls.Add(new DebugButton(label, action, destructive));
            return this;
        }

        public DebugPageBuilder Toggle(
            string label,
            Func<bool> getValue,
            Func<bool, CancellationToken, Task> setValue)
        {
            _controls.Add(new DebugToggle(label, getValue, setValue));
            return this;
        }

        public DebugPageBuilder Slider(
            string label,
            float minimum,
            float maximum,
            Func<float> getValue,
            Action<float> setValue)
        {
            _controls.Add(
                new DebugSlider(
                    label,
                    minimum,
                    maximum,
                    getValue,
                    setValue));

            return this;
        }

        public DebugPageBuilder TextField(
            string label,
            Func<string> getValue,
            Action<string> setValue,
            string placeholder = "")
        {
            _controls.Add(
                new DebugTextField(
                    label,
                    getValue,
                    setValue,
                    placeholder));

            return this;
        }

        public DebugPage Build()
        {
            return new DebugPage(
                _id,
                _displayName,
                _controls,
                _open);
        }

        public DebugPageBuilder OnOpen(Func<CancellationToken, Task> open)
        {
            _open = open ?? throw new ArgumentNullException(nameof(open));
            return this;
        }

        public DebugPageBuilder When(Func<bool> visible)
        {
            if (_controls.Count == 0)
            {
                throw new InvalidOperationException("Add a control before its visibility condition.");
            }
            _controls[_controls.Count - 1].VisibleWhen =
                visible ?? throw new ArgumentNullException(nameof(visible));
            return this;
        }

        public DebugPageBuilder Control(DebugControl control)
        {
            _controls.Add(control ?? throw new ArgumentNullException(nameof(control)));
            return this;
        }
    }
}
