using System;

namespace UnityArchitect.Systems.Events
{
    public interface IEventBus
    {
        int SubscriberCount { get; }

        IDisposable Subscribe<TEvent>(
            Action<TEvent> handler,
            int priority = 0);

        void Publish<TEvent>(TEvent message);

        int GetSubscriberCount<TEvent>();

        void Clear();
    }
}
