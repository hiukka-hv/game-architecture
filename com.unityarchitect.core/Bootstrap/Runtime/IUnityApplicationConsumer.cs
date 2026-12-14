using System;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    /// <summary>A scene component that receives the application services once the application is built.</summary>
    public interface IUnityApplicationConsumer
    {
        void Initialize(IServiceProvider serviceProvider);
    }
}
