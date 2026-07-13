using System;

namespace UnityArchitect.Systems.Resource
{
    public interface IResourceHandle : IDisposable
    {
        string Key { get; }

        Type ResourceType { get; }

        bool IsReleased { get; }

        object Value { get; }

        void Release();
    }

    public interface IResourceHandle<out TResource> :
        IResourceHandle
    {
        new TResource Value { get; }
    }
}