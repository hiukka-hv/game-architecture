namespace UnityArchitect.Core.DependencyInjection
{
    /// <summary>How long a resolved service lives: one instance per scope, or a new instance per resolution.</summary>
    public enum ServiceLifetime
    {
        Singleton,
        Transient
    }
}
