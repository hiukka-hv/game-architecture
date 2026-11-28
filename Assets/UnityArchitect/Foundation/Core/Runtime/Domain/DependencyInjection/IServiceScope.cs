using System;

namespace UnityArchitect.Core.DependencyInjection
{
    /// <summary>
    /// A child service scope built from a <see cref="ServiceCollection"/> on top of a parent provider.
    /// </summary>
    /// <remarks>
    /// Resolution checks this scope's single registrations, then its collection registrations, then
    /// the parent. Collections are not merged with the parent: once a scope registers an element of a
    /// collection type, the parent's elements of that type are hidden. The scope owns and disposes only
    /// services it created, in reverse creation order; disposing it never disposes parent services.
    /// Resolution and factories run under the scope's lock, so a factory must not block on another
    /// thread that resolves services or wait for main-thread work.
    /// </remarks>
    public interface IServiceScope :
        IServiceProvider,
        IDisposable
    {
    }
}
