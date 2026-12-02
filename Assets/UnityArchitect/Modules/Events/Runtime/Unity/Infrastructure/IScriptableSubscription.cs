using System;
using System.Reflection;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Events
{
    public interface IScriptableSubscription : IDisposable
    {
        bool IsActive { get; }
    }
}
