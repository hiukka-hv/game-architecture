using System;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    public interface IUnityApplicationConsumer
    {
        void Initialize(
            IServiceProvider serviceProvider);
    }

    public interface IUnityApplicationStartConsumer :
        IUnityApplicationConsumer
    {
        void StartApplication();
    }
}
