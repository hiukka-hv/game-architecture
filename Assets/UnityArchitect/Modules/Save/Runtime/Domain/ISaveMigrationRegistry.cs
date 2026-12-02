using System;

namespace UnityArchitect.Systems.Save
{
    /// <summary>
    /// Registers one-step schema migrations. Each migration advances exactly one schema version.
    /// </summary>
    public interface ISaveMigrationRegistry
    {
        void Register<TValue>(int fromSchemaVersion, int toSchemaVersion, Func<TValue, TValue> migration);
    }
}
