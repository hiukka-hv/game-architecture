using System;

namespace Game.Debugging
{
    internal sealed class DebugDataField
    {
        public DebugDataField(string name, string value, DebugDataValueKind kind, string warning = "", bool isNull = false)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Field name is required.", nameof(name));
            }
            IsNull = isNull;
            Name = name;
            Value = value ?? string.Empty;
            Kind = kind;
            Warning = warning ?? string.Empty;
        }

        public bool IsNull { get; }
        public string Name { get; }
        public string Value { get; }
        public DebugDataValueKind Kind { get; }
        public string Warning { get; }
    }
}
