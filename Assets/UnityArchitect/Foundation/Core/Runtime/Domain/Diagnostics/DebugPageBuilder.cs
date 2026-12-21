using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Core.Diagnostics
{
    /// <summary>Fluent builder for a <see cref="DebugPage"/>; <see cref="When"/> applies to the control added last.</summary>
    public sealed class DebugPageBuilder
    {
        private readonly string _id;
        private readonly string _displayName;
        private Func<CancellationToken, Task> _open;
        private readonly List<DebugControl> _controls = new List<DebugControl>();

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

        public DebugPageBuilder Button(string label, Func<CancellationToken, Task> action, bool destructive = false)
        {
            _controls.Add(new DebugButton(label, action, destructive));
            return this;
        }

        public DebugPageBuilder Toggle(string label, Func<bool> getValue, Func<bool, CancellationToken, Task> setValue)
        {
            _controls.Add(new DebugToggle(label, getValue, setValue));
            return this;
        }

        public DebugPageBuilder Slider(string label, float minimum, float maximum, Func<float> getValue, Action<float> setValue)
        {
            _controls.Add(new DebugSlider(label, minimum, maximum, getValue, setValue));

            return this;
        }

        public DebugPageBuilder TextField(string label, Func<string> getValue, Action<string> setValue, string placeholder = "")
        {
            _controls.Add(new DebugTextField(label, getValue, setValue, placeholder));

            return this;
        }

        /// <summary>A text field for a whole number; a phone shows its number keyboard for it.</summary>
        public DebugPageBuilder NumberField(
            string label,
            Func<string> getValue,
            Action<string> setValue,
            string placeholder = "")
        {
            _controls.Add(new DebugTextField(label, getValue, setValue, placeholder, isNumber: true));
            return this;
        }

        public DebugPage Build()
        {
            return new DebugPage(_id, _displayName, _controls, _open);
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
            _controls[_controls.Count - 1].VisibleWhen = visible ?? throw new ArgumentNullException(nameof(visible));
            return this;
        }

        public DebugPageBuilder Control(DebugControl control)
        {
            _controls.Add(control ?? throw new ArgumentNullException(nameof(control)));
            return this;
        }
    }
}
