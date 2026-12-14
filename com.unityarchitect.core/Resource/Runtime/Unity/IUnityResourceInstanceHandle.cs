using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource
{
    /// <summary>
    /// Owns one GameObject created by the Unity resource service.
    /// Releasing the handle destroys the instance and releases its
    /// Addressables operation exactly once.
    /// </summary>
    public interface IUnityResourceInstanceHandle : IDisposable
    {
        string Key { get; }

        GameObject Instance { get; }

        bool IsReleased { get; }

        void Release();
    }
}
