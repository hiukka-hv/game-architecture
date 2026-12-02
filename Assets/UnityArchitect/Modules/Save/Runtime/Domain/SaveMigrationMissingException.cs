using System;

namespace UnityArchitect.Systems.Save
{
    internal sealed class SaveMigrationMissingException : Exception
    {
        public SaveMigrationMissingException(Type valueType, int fromSchemaVersion, int toSchemaVersion)
            : base(
                $"No migration is registered for '{valueType.FullName}' " +
                $"from schema {fromSchemaVersion} to {toSchemaVersion}.")
        {
        }
    }
}
