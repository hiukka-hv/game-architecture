using System;

namespace UnityArchitect.Systems.Resource
{
    /// <summary>
    /// Owns one loaded asset. Releasing or disposing the handle frees the asset exactly once.
    /// </summary>
    public interface IResourceHandle : IDisposable
    {
        string Key { get; }

        Type ResourceType { get; }

        bool IsReleased { get; }

        object Value { get; }

        void Release();
    }

    /// <summary>
    /// Typed view of <see cref="IResourceHandle"/>. <c>Value</c> throws once the handle is released.
    /// </summary>
    public interface IResourceHandle<out TResource> :
        IResourceHandle
    {
        new TResource Value { get; }
    }
}