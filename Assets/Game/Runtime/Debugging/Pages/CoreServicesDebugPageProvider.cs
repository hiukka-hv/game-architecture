using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Events;
using UnityArchitect.Systems.Pooling;
using UnityArchitect.Systems.Time;

namespace Game.Debugging
{
    internal sealed class CoreServicesDebugPageProvider :
        IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly IObjectPool<PoolProbe> _pool;
        private readonly List<PoolProbe> _rented = new List<PoolProbe>();
        private IDisposable _eventSubscription;
        private int _publishedEvents;
        private int _receivedEvents;
        private int _createdObjects;
        private int _destroyedObjects;

        public string Id => "core-services";
        public string DisplayName => "Core";
        public int Order => 5;

        public CoreServicesDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
            _pool = _services.Get<IObjectPoolFactory>().Create(
                () => new PoolProbe(++_createdObjects),
                onDestroy: item => _destroyedObjects++,
                initialCapacity: 2,
                maximumSize: 8);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Event Bus")
                .Value(
                    "All Subscribers",
                    () => _services.Get<IEventBus>().SubscriberCount.ToString())
                .Value("Published Probes", () => _publishedEvents.ToString())
                .Value("Received Probes", () => _receivedEvents.ToString())
                .Button("Subscribe Probe", SubscribeProbeAsync)
                .Button("Publish Probe", PublishProbeAsync)
                .Button("Unsubscribe Probe", UnsubscribeProbeAsync)
                .Header("Clock")
                .Value("UTC", () => _services.Get<IClock>().UtcNow.ToString("O"))
                .Value(
                    "Monotonic Elapsed",
                    () => $"{_services.Get<IClock>().Elapsed.TotalSeconds:0.000}s")
                .Value(
                    "Delta / Unscaled",
                    () =>
                        $"{_services.Get<IGameClock>().DeltaTime:0.0000} / " +
                        $"{_services.Get<IGameClock>().UnscaledDeltaTime:0.0000}")
                .Slider(
                    "Time Scale",
                    0f,
                    2f,
                    () => _services.Get<IGameClock>().TimeScale,
                    value => _services.Get<IGameClock>().SetTimeScale(value))
                .Button(
                    "Pause Game Time",
                    token =>
                    {
                        _services.Get<IGameClock>().Pause();
                        return Task.CompletedTask;
                    })
                .Button(
                    "Resume Game Time",
                    token =>
                    {
                        _services.Get<IGameClock>().Resume();
                        return Task.CompletedTask;
                    })
                .Header("Object Pool")
                .Value("Created / Destroyed", () => $"{_createdObjects} / {_destroyedObjects}")
                .Value("All", () => _pool.CountAll.ToString())
                .Value("Active", () => _pool.CountActive.ToString())
                .Value("Inactive", () => _pool.CountInactive.ToString())
                .Value(
                    "Last Rented Id",
                    () => _rented.Count > 0
                        ? _rented[_rented.Count - 1].Id.ToString()
                        : "None")
                .Button("Rent Object", RentObjectAsync)
                .Button("Return Last Object", ReturnObjectAsync)
                .Button("Clear Inactive Pool", ClearPoolAsync, true)
                .Build();
        }

        private Task SubscribeProbeAsync(CancellationToken token)
        {
            if (_eventSubscription == null)
            {
                _eventSubscription = _services.Get<IEventBus>()
                    .Subscribe<DebugProbeEvent>(message => _receivedEvents++);
            }

            return Task.CompletedTask;
        }

        private Task PublishProbeAsync(CancellationToken token)
        {
            int sequence = ++_publishedEvents;
            _services.Get<IEventBus>().Publish(new DebugProbeEvent(sequence));
            return Task.CompletedTask;
        }

        private Task UnsubscribeProbeAsync(CancellationToken token)
        {
            _eventSubscription?.Dispose();
            _eventSubscription = null;
            return Task.CompletedTask;
        }

        private Task RentObjectAsync(CancellationToken token)
        {
            _rented.Add(_pool.Rent());
            return Task.CompletedTask;
        }

        private Task ReturnObjectAsync(CancellationToken token)
        {
            if (_rented.Count == 0)
            {
                throw new InvalidOperationException("No rented object to return.");
            }

            int lastIndex = _rented.Count - 1;
            PoolProbe item = _rented[lastIndex];
            _rented.RemoveAt(lastIndex);
            _pool.Return(item);
            return Task.CompletedTask;
        }

        private Task ClearPoolAsync(CancellationToken token)
        {
            _pool.Clear();
            return Task.CompletedTask;
        }

        private sealed class PoolProbe
        {
            public int Id { get; }

            public PoolProbe(int id)
            {
                Id = id;
            }
        }

        private readonly struct DebugProbeEvent
        {
            public int Sequence { get; }

            public DebugProbeEvent(int sequence)
            {
                Sequence = sequence;
            }
        }
    }

}
