namespace UnityArchitect.Editor.PackageManagement
{
    internal enum UnityArchitectScopedRegistryState
    {
        Ready = 0,
        Missing = 1,
        MissingScopes = 2,
        Conflict = 3,
        InvalidManifest = 4
    }
}
