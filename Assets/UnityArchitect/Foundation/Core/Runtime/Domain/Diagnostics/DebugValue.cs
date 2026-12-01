using System;

namespace UnityArchitect.Core.Diagnostics
{
    public sealed class DebugValue : DebugControl
    {
        private readonly Func<string> _value;

        public DebugValue(string label, Func<string> value)
            : base(label)
        {
            _value = value ?? throw new ArgumentNullException(nameof(value));
        }

        public string GetValue()
        {
            return _value() ?? string.Empty;
        }
    }
}
