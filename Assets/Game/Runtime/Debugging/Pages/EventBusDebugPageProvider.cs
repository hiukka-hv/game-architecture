using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Events;

namespace Game.Debugging
{
    internal sealed class EventBusDebugPageProvider :
        IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly List<IDisposable> _ownedSubscriptions =
            new List<IDisposable>();
        private int _published;
        private int _received;
        private string _dispatchOrder = "None";
        private string _mutationResult = "Not executed";
        private string _exceptionResult = "Not executed";

        public string Id => "event-bus";
        public string DisplayName => "Event Bus";
        public int Order => 6;

        public EventBusDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("State")
                .Value(
                    "All Subscribers",
                    () => GetBus().SubscriberCount.ToString())
                .Value(
                    "Probe Subscribers",
                    () => GetBus()
                        .GetSubscriberCount<PriorityProbeEvent>()
                        .ToString())
                .Value("Published / Received", () => $"{_published} / {_received}")
                .Value("Dispatch Order", () => _dispatchOrder)
                .Header("Priority")
                .Button("Subscribe Priority Probes", SubscribePriorityAsync)
                .Button("Publish Priority Probe", PublishPriorityAsync)
                .Button(
                    "Clear Owned Subscriptions",
                    ClearOwnedSubscriptionsAsync,
                    true)
                .Header("Safety")
                .Value("Mutation Probe", () => _mutationResult)
                .Value("Exception Probe", () => _exceptionResult)
                .Button("Run Unsubscribe-During-Publish", RunMutationProbeAsync)
                .Button("Run Exception Continuation", RunExceptionProbeAsync)
                .Build();
        }

        private Task SubscribePriorityAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ClearOwnedSubscriptions();

            _ownedSubscriptions.Add(
                GetBus().Subscribe<PriorityProbeEvent>(
                    message => RecordDispatch("Normal"),
                    0));
            _ownedSubscriptions.Add(
                GetBus().Subscribe<PriorityProbeEvent>(
                    message => RecordDispatch("Low"),
                    -10));
            _ownedSubscriptions.Add(
                GetBus().Subscribe<PriorityProbeEvent>(
                    message => RecordDispatch("High"),
                    10));
            _dispatchOrder = "Ready";
            return Task.CompletedTask;
        }

        private Task PublishPriorityAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            _dispatchOrder = string.Empty;
            _published++;
            GetBus().Publish(new PriorityProbeEvent());

            if (string.IsNullOrEmpty(_dispatchOrder))
            {
                _dispatchOrder = "No subscribers";
            }

            return Task.CompletedTask;
        }

        private Task ClearOwnedSubscriptionsAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ClearOwnedSubscriptions();
            _dispatchOrder = "Owned subscriptions cleared";
            return Task.CompletedTask;
        }

        private Task RunMutationProbeAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            IEventBus bus = GetBus();
            IDisposable low = null;
            string order = string.Empty;

            IDisposable high = bus.Subscribe<MutationProbeEvent>(
                message =>
                {
                    order = "High";
                    low?.Dispose();
                },
                10);
            low = bus.Subscribe<MutationProbeEvent>(
                message => order += " > Low",
                -10);

            try
            {
                bus.Publish(new MutationProbeEvent());
                _mutationResult = order == "High"
                    ? "Passed · later subscriber skipped"
                    : $"Failed · {order}";
            }
            finally
            {
                high.Dispose();
                low.Dispose();
            }

            return Task.CompletedTask;
        }

        private Task RunExceptionProbeAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            IEventBus bus = GetBus();
            bool continued = false;

            IDisposable failing = bus.Subscribe<ExceptionProbeEvent>(
                message => throw new InvalidOperationException(
                    "Expected Event Bus debug subscriber failure."),
                10);
            IDisposable following = bus.Subscribe<ExceptionProbeEvent>(
                message => continued = true,
                0);

            try
            {
                bus.Publish(new ExceptionProbeEvent());
                _exceptionResult = "Failed · exception was not reported";
            }
            catch (AggregateException exception)
            {
                _exceptionResult =
                    $"{exception.InnerExceptions.Count} error · " +
                    $"continued={continued}";
            }
            finally
            {
                failing.Dispose();
                following.Dispose();
            }

            return Task.CompletedTask;
        }

        private void RecordDispatch(string label)
        {
            _received++;
            _dispatchOrder = string.IsNullOrEmpty(_dispatchOrder)
                ? label
                : $"{_dispatchOrder} > {label}";
        }

        private void ClearOwnedSubscriptions()
        {
            for (int index = 0;
                 index < _ownedSubscriptions.Count;
                 index++)
            {
                _ownedSubscriptions[index]?.Dispose();
            }

            _ownedSubscriptions.Clear();
        }

        private IEventBus GetBus()
        {
            return _services.Get<IEventBus>();
        }

        private readonly struct PriorityProbeEvent
        {
        }

        private readonly struct MutationProbeEvent
        {
        }

        private readonly struct ExceptionProbeEvent
        {
        }
    }
}
