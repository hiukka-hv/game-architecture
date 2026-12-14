using System;

namespace UnityArchitect.Core.Diagnostics
{
    /// <summary>Edits a single line of text; null values read and write as empty.</summary>
    public sealed class DebugTextField : DebugControl
    {
        private readonly Func<string> _getValue;
        private readonly Action<string> _setValue;

        public string Placeholder { get; }

        public DebugTextField(string label, Func<string> getValue, Action<string> setValue, string placeholder = "")
            : base(label)
        {
            _getValue = getValue ?? throw new ArgumentNullException(nameof(getValue));
            _setValue = setValue ?? throw new ArgumentNullException(nameof(setValue));
            Placeholder = placeholder ?? string.Empty;
        }

        public string GetValue() => _getValue() ?? string.Empty;

        public void SetValue(string value)
        {
            _setValue(value ?? string.Empty);
        }
    }
}
