using System;

namespace UnityArchitect.Systems.Events
{
    /// <summary>
    /// Owns one event subscription. Dispose it when the subscriber's scope
    /// ends. Disposal does not interrupt a handler that has already started.
    /// </summary>
    public interface IEventSubscription : IDisposable
    {
        bool IsActive { get; }
    }

    public interface IEventBus
    {
        int SubscriberCount { get; }

        /// <summary>
        /// Subscribes a synchronous handler. Higher priorities run first;
        /// equal priorities preserve subscription order.
        /// </summary>
        IEventSubscription Subscribe<TEvent>(
            Action<TEvent> handler,
            int priority = 0);

        /// <summary>
        /// Publishes synchronously on the calling thread. All active handlers
        /// are attempted before subscriber failures are rethrown together as
        /// an <see cref="AggregateException"/>.
        /// </summary>
        void Publish<TEvent>(TEvent message);

        int GetSubscriberCount<TEvent>();
    }
}
