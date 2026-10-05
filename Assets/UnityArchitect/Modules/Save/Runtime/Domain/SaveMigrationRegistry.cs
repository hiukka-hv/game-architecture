using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Save
{
    internal sealed class SaveMigrationRegistry : ISaveMigrationRegistry
    {
        private readonly object _gate = new object();
        private readonly Dictionary<MigrationKey, Delegate> _migrations =
            new Dictionary<MigrationKey, Delegate>();

        public void Register<TValue>(
            int fromSchemaVersion,
            int toSchemaVersion,
            Func<TValue, TValue> migration)
        {
            if (fromSchemaVersion < 0 || fromSchemaVersion == int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(fromSchemaVersion));
            }

            if (toSchemaVersion < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(toSchemaVersion));
            }

            if (toSchemaVersion != fromSchemaVersion + 1)
            {
                throw new ArgumentException(
                    "Save migrations must advance exactly one schema version.",
                    nameof(toSchemaVersion));
            }

            if (migration == null)
            {
                throw new ArgumentNullException(nameof(migration));
            }

            MigrationKey key =
                new MigrationKey(typeof(TValue), fromSchemaVersion);

            lock (_gate)
            {
                if (_migrations.ContainsKey(key))
                {
                    throw new InvalidOperationException(
                        $"Save migration for '{typeof(TValue).FullName}' " +
                        $"from schema {fromSchemaVersion} is already registered.");
                }

                _migrations.Add(key, migration);
            }
        }

        internal TValue Migrate<TValue>(
            TValue value,
            int fromSchemaVersion,
            int targetSchemaVersion)
        {
            TValue currentValue = value;

            for (int version = fromSchemaVersion;
                 version < targetSchemaVersion;
                 version++)
            {
                Delegate migration;
                MigrationKey key =
                    new MigrationKey(typeof(TValue), version);

                lock (_gate)
                {
                    _migrations.TryGetValue(key, out migration);
                }

                if (!(migration is Func<TValue, TValue> typedMigration))
                {
                    throw new SaveMigrationMissingException(
                        typeof(TValue),
                        version,
                        version + 1);
                }

                currentValue = typedMigration(currentValue);

                if (ReferenceEquals(currentValue, null))
                {
                    throw new InvalidOperationException(
                        $"Save migration for '{typeof(TValue).FullName}' " +
                        $"from schema {version} returned null.");
                }
            }

            return currentValue;
        }

        private readonly struct MigrationKey : IEquatable<MigrationKey>
        {
            private readonly Type _valueType;
            private readonly int _fromSchemaVersion;

            public MigrationKey(Type valueType, int fromSchemaVersion)
            {
                _valueType = valueType;
                _fromSchemaVersion = fromSchemaVersion;
            }

            public bool Equals(MigrationKey other)
            {
                return _valueType == other._valueType &&
                       _fromSchemaVersion == other._fromSchemaVersion;
            }

            public override bool Equals(object value)
            {
                return value is MigrationKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((_valueType != null
                                ? _valueType.GetHashCode()
                                : 0) * 397) ^
                           _fromSchemaVersion;
                }
            }
        }
    }

    internal sealed class SaveMigrationMissingException : Exception
    {
        public SaveMigrationMissingException(
            Type valueType,
            int fromSchemaVersion,
            int toSchemaVersion)
            : base(
                $"No migration is registered for '{valueType.FullName}' " +
                $"from schema {fromSchemaVersion} to {toSchemaVersion}.")
        {
        }
    }
}
