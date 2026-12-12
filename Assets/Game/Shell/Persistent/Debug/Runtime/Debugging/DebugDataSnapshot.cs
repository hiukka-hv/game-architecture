using System;
using System.Collections.Generic;

namespace Game.Debugging
{
    internal sealed class DebugDataSnapshot
    {
        public DebugDataSnapshot(object owner, long revision, params DebugDataField[] fields)
        {
            Owner = owner ?? throw new ArgumentNullException(nameof(owner));
            Revision = revision;
            if (fields == null)
            {
                throw new ArgumentException("Fields are required.", nameof(fields));
            }
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            foreach (DebugDataField field in fields)
            {
                if (field == null || !names.Add(field.Name))
                {
                    throw new ArgumentException("Fields must be non-null and unique.", nameof(fields));
                }
            }
            Fields = Array.AsReadOnly((DebugDataField[])fields.Clone());
        }

        public DebugDataSnapshot(object owner, long revision, DebugDataDocument document)
            : this(owner, revision, new List<DebugDataField>(
                (document ?? throw new ArgumentNullException(nameof(document))).Fields).ToArray())
        {
            Document = document;
            Context = owner;
        }

        public DebugDataSnapshot(
            object owner, long revision, DebugDataDocument document, object context, string contextLabel)
            : this(owner, revision, document)
        {
            Context = context ?? throw new ArgumentNullException(nameof(context));
            ContextLabel = contextLabel ?? string.Empty;
        }

        public object Context { get; }
        public string ContextLabel { get; } = "Application / current owner";

        public DebugDataSnapshot WithDocument(DebugDataDocument document)
        {
            return new DebugDataSnapshot(Owner, Revision, document, Context ?? Owner, ContextLabel);
        }

        public DebugDataDocument Document { get; }

        public DebugDataSnapshot WithValue(string name, string value)
        {
            if (Document != null)
            {
                return WithDocument(Document.SetValue(name, value));
            }
            DebugDataField[] fields = new List<DebugDataField>(Fields).ToArray();
            for (int index = 0; index < fields.Length; index++)
            {
                if (fields[index].Name == name)
                {
                    fields[index] = new DebugDataField(name, value, fields[index].Kind, fields[index].Warning);
                    return new DebugDataSnapshot(Owner, Revision, fields);
                }
            }
            throw new ArgumentException("Unknown field: " + name);
        }

        public string GetValue(string name)
        {
            foreach (DebugDataField field in Fields)
            {
                if (field.Name == name)
                {
                    return field.Value;
                }
            }
            throw new ArgumentException("Missing field: " + name);
        }

        public void RequireDraft(DebugDataSnapshot draft)
        {
            if (draft == null || !ReferenceEquals(Owner, draft.Owner) || Revision != draft.Revision ||
                !ReferenceEquals(Context, draft.Context))
            {
                throw new InvalidOperationException("The draft belongs to another runtime snapshot.");
            }
            if (Document == null)
            {
                if (Fields.Count != draft.Fields.Count)
                {
                    throw new ArgumentException("Draft fields changed.");
                }
                for (int index = 0; index < Fields.Count; index++)
                {
                    if (Fields[index].Name != draft.Fields[index].Name ||
                        Fields[index].Kind != draft.Fields[index].Kind)
                    {
                        throw new ArgumentException("Draft fields changed.");
                    }
                }
            }
        }

        public object Owner { get; }
        public long Revision { get; }
        public IReadOnlyList<DebugDataField> Fields { get; }

        public void RequireCurrent(DebugDataSnapshot current)
        {
            if (current == null || !ReferenceEquals(Owner, current.Owner) || Revision != current.Revision ||
                !ReferenceEquals(Context, current.Context) ||
                Fields.Count != current.Fields.Count)
            {
                throw new InvalidOperationException("Data changed. Revert Draft / Reload before editing again.");
            }
            for (int index = 0; index < Fields.Count; index++)
            {
                if (Fields[index].Name != current.Fields[index].Name ||
                    Fields[index].Value != current.Fields[index].Value ||
                    Fields[index].Kind != current.Fields[index].Kind ||
                    Fields[index].IsNull != current.Fields[index].IsNull)
                {
                    throw new InvalidOperationException("Data changed. Cancel / Reload before editing again.");
                }
            }
        }
    }
}
