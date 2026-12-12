using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Unity.Services.Authentication;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.Threading;
using Owner = UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveSessionOwner;
using Reader = UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveCandidateReader;

namespace Game.PlayerProgress.Tests
{
    public sealed class UnityCloudSaveSessionOwnerTests
    {
        [Test]
        public async Task TryCapture_WhenUnauthorized_InvalidatesPreviouslyCapturedWork()
        {
            FakeIdentity source = new FakeIdentity();
            Owner owner = new Owner(source, new Dispatcher());
            Assert.That(owner.TryCapture(out Owner.Operation operation), Is.True);
            source.Value = null;
            Assert.That(owner.TryCapture(out Owner.Operation denied), Is.False);
            Assert.That(denied, Is.Null);
            Assert.That(operation.IsCurrent, Is.False);
            operation.Dispose();
            await owner.CloseAsync();
            Assert.That(source.SubscriberCount, Is.Zero);
        }

        [TestCase("subject")]
        [TestCase("project")]
        [TestCase("environment")]
        public async Task TryCapture_WhenIdentityChanges_RejectsOldGeneration(string field)
        {
            FakeIdentity source = new FakeIdentity();
            Owner owner = new Owner(source, new Dispatcher());
            owner.TryCapture(out Owner.Operation first);
            source.Value = new Owner.Identity(field == "project" ? "other" : "project",
                field == "environment" ? "other" : "environment", field == "subject" ? "B" : "A", "token");
            owner.TryCapture(out Owner.Operation second);
            Assert.That(first.IsCurrent, Is.False);
            Assert.That(second.IsCurrent, Is.True);
            first.Dispose();
            second.Dispose();
            await owner.CloseAsync();
        }

        [TestCase("sign-out")]
        [TestCase("expired")]
        [TestCase("A-B-A")]
        public async Task TryCapture_WhenInvalidatedBetweenSameSubjectSessions_NeverRevivesOldWork(string reason)
        {
            FakeIdentity source = new FakeIdentity();
            Owner owner = new Owner(source, new Dispatcher());
            owner.TryCapture(out Owner.Operation first);
            source.Invalidate();
            if (reason == "A-B-A")
            {
                source.Value = new Owner.Identity("project", "environment", "B", "other");
                source.Invalidate();
                source.Value = new Owner.Identity("project", "environment", "A", "token");
            }
            owner.TryCapture(out Owner.Operation second);
            Assert.That(first.IsCurrent, Is.False);
            Assert.That(second.IsCurrent, Is.True);
            Assert.That(second.Session.Generation, Is.GreaterThan(first.Session.Generation));
            first.Dispose();
            second.Dispose();
            await owner.CloseAsync();
        }

        [Test]
        public async Task TryCapture_WhenOnlyTokenRefreshes_PreservesAccountAndFreezesEachToken()
        {
            FakeIdentity source = new FakeIdentity();
            Owner owner = new Owner(source, new Dispatcher());
            owner.TryCapture(out Owner.Operation first);
            source.Value = new Owner.Identity("project", "environment", "A", "refreshed");
            owner.TryCapture(out Owner.Operation second);
            Assert.That(first.Session.AccessToken, Is.EqualTo("token"));
            Assert.That(second.Session.AccessToken, Is.EqualTo("refreshed"));
            Assert.That(first.IsCurrent, Is.True);
            first.Dispose();
            second.Dispose();
            await owner.CloseAsync();
        }

        [Test]
        public async Task StopAndDrainAsync_WhenOperationsRemain_BlocksCaptureAndWaitsForEverySettlement()
        {
            Owner owner = new Owner(new FakeIdentity(), new Dispatcher());
            owner.TryCapture(out Owner.Operation first);
            owner.TryCapture(out Owner.Operation second);
            Task drain = owner.StopAndDrainAsync();
            Assert.That(drain.IsCompleted, Is.False);
            Assert.That(owner.StopAndDrainAsync(), Is.SameAs(drain));
            Assert.That(owner.TryCapture(out _), Is.False);
            Assert.Throws<InvalidOperationException>(() => owner.Resume());
            Assert.That(first.IsCurrent, Is.False);
            first.Dispose();
            first.Dispose();
            Assert.That(drain.IsCompleted, Is.False);
            await Task.Run(() => second.Dispose());
            await drain;
            owner.Resume();
            Assert.That(owner.TryCapture(out Owner.Operation next), Is.True);
            next.Dispose();
            await owner.CloseAsync();
        }

        [Test]
        public async Task CloseAsync_WhenPending_IsPermanentAndIdempotentUntilSettled()
        {
            FakeIdentity source = new FakeIdentity();
            Owner owner = new Owner(source, new Dispatcher());
            owner.TryCapture(out Owner.Operation operation);
            Task close = owner.CloseAsync();
            Assert.That(owner.CloseAsync(), Is.SameAs(close));
            Assert.That(close.IsCompleted, Is.False);
            Assert.That(source.SubscriberCount, Is.Zero);
            Assert.That(owner.TryCapture(out _), Is.False);
            Assert.Throws<ObjectDisposedException>(() => owner.Resume());
            operation.Dispose();
            await close;
            Assert.That(operation.CurrentGeneration(), Is.EqualTo(-1));
            await owner.CloseAsync();
        }

        [Test]
        public async Task ReadAsync_WhenCallerCancelsButTransportStillRuns_DrainRemainsPending()
        {
            FakeIdentity source = new FakeIdentity();
            Owner owner = new Owner(source, new Dispatcher());
            owner.TryCapture(out Owner.Operation operation);
            GateTransport transport = new GateTransport();
            CancellationTokenSource cancellation = new CancellationTokenSource();
            Task<Reader.Observation> read = ReadOwnedAsync(operation, transport, cancellation.Token);
            cancellation.Cancel();
            Task drain = owner.StopAndDrainAsync();
            Assert.That(read.IsCompleted, Is.False);
            Assert.That(drain.IsCompleted, Is.False);
            transport.Complete();
            Assert.That((await read).State, Is.EqualTo(Reader.Status.Canceled));
            await drain;
            await owner.CloseAsync();
            cancellation.Dispose();
        }

        [Test]
        public async Task ReadAsync_WhenIdentityInvalidatesDuringNetworkWait_RejectsLateResult()
        {
            FakeIdentity source = new FakeIdentity();
            Owner owner = new Owner(source, new Dispatcher());
            owner.TryCapture(out Owner.Operation operation);
            GateTransport transport = new GateTransport();
            Task<Reader.Observation> read = ReadOwnedAsync(operation, transport, default);
            source.Invalidate();
            transport.Complete();
            Assert.That((await read).State, Is.EqualTo(Reader.Status.StaleSession));
            Assert.That(transport.Calls, Is.EqualTo(1));
            await owner.CloseAsync();
        }

        [Test]
        public async Task TryCapture_WhenSourceThrows_InvalidatesExistingOperations()
        {
            FakeIdentity source = new FakeIdentity();
            Owner owner = new Owner(source, new Dispatcher());
            owner.TryCapture(out Owner.Operation operation);
            source.ShouldThrow = true;
            Assert.Throws<InvalidOperationException>(() => owner.TryCapture(out _));
            Assert.That(operation.IsCurrent, Is.False);
            operation.Dispose();
            await owner.CloseAsync();
        }

        [Test]
        public async Task Lifecycle_WhenOffMainThread_RejectsSdkAccessButAllowsGenerationCheck()
        {
            Dispatcher dispatcher = new Dispatcher();
            Owner owner = new Owner(new FakeIdentity(), dispatcher);
            owner.TryCapture(out Owner.Operation operation);
            dispatcher.IsMainThread = false;
            Assert.Throws<InvalidOperationException>(() => owner.TryCapture(out _));
            Assert.Throws<InvalidOperationException>(() => owner.StopAndDrainAsync());
            Assert.Throws<InvalidOperationException>(() => owner.Resume());
            Assert.Throws<InvalidOperationException>(() => owner.CloseAsync());
            Assert.That(await Task.Run(() => operation.IsCurrent), Is.True);
            operation.Dispose();
            dispatcher.IsMainThread = true;
            await owner.CloseAsync();
        }

        [TestCase("IsSignedIn")]
        [TestCase("IsAuthorized")]
        [TestCase("IsExpired")]
        [TestCase("AccessToken")]
        [TestCase("PlayerId")]
        public void Capture_WhenSdkHasCachedButUnauthorizedIdentity_ReturnsNoSession(string field)
        {
            IAuthenticationService service = DispatchProxy.Create<IAuthenticationService, AuthenticationProxy>();
            AuthenticationProxy proxy = (AuthenticationProxy)(object)service;
            if (field == "IsExpired")
            {
                proxy.Values[field] = true;
            }
            else
            {
                proxy.Values[field] = field == "AccessToken" || field == "PlayerId" ? (object)"" : false;
            }
            using (UnityServicesCloudSaveIdentitySource source = new UnityServicesCloudSaveIdentitySource(
                service, new Dispatcher(), "project", "environment"))
            {
                Assert.That(source.Capture(), Is.Null);
            }
            Assert.That(proxy.Subscribers, Is.Zero);
        }

        [TestCase("SignedIn")]
        [TestCase("SignedOut")]
        [TestCase("Expired")]
        [TestCase("PlayerIdChanged")]
        public async Task Capture_WhenSdkLifecycleEventOccurs_InvalidatesReaderGeneration(string eventName)
        {
            IAuthenticationService service = DispatchProxy.Create<IAuthenticationService, AuthenticationProxy>();
            AuthenticationProxy proxy = (AuthenticationProxy)(object)service;
            Dispatcher dispatcher = new Dispatcher();
            using (UnityServicesCloudSaveIdentitySource source = new UnityServicesCloudSaveIdentitySource(
                service, dispatcher, "project", "environment"))
            {
                Owner owner = new Owner(source, dispatcher);
                owner.TryCapture(out Owner.Operation operation);
                proxy.Raise(eventName);
                Assert.That(operation.IsCurrent, Is.False);
                operation.Dispose();
                await owner.CloseAsync();
            }
            Assert.That(proxy.Subscribers, Is.Zero);
        }

        [Test]
        public async Task Dispose_WhenSdkSourceCloses_InvalidatesOwnerAndUnsubscribes()
        {
            IAuthenticationService service = DispatchProxy.Create<IAuthenticationService, AuthenticationProxy>();
            AuthenticationProxy proxy = (AuthenticationProxy)(object)service;
            Dispatcher dispatcher = new Dispatcher();
            UnityServicesCloudSaveIdentitySource source = new UnityServicesCloudSaveIdentitySource(
                service, dispatcher, "project", "environment");
            Owner owner = new Owner(source, dispatcher);
            owner.TryCapture(out Owner.Operation operation);
            source.Dispose();
            source.Dispose();
            Assert.That(operation.IsCurrent, Is.False);
            Assert.That(proxy.Subscribers, Is.Zero);
            Assert.Throws<ObjectDisposedException>(() => source.Capture());
            operation.Dispose();
            await owner.CloseAsync();
        }

        private static async Task<Reader.Observation> ReadOwnedAsync(Owner.Operation operation,
            ICloudSaveHttpTransport transport, CancellationToken cancellationToken)
        {
            using (operation)
            {
                return await new Reader(transport).ReadAsync(
                    operation.Session, operation.CurrentGeneration, cancellationToken);
            }
        }

        private sealed class FakeIdentity : Owner.IIdentitySource
        {
            private Action _invalidated;
            internal Owner.Identity Value = new Owner.Identity("project", "environment", "A", "token");
            internal bool ShouldThrow;
            internal int SubscriberCount => _invalidated?.GetInvocationList().Length ?? 0;
            public event Action Invalidated
            {
                add => _invalidated += value;
                remove => _invalidated -= value;
            }

            public Owner.Identity Capture()
            {
                if (ShouldThrow)
                {
                    throw new InvalidOperationException("Synthetic source failure.");
                }
                return Value;
            }

            internal void Invalidate() => _invalidated?.Invoke();
        }

        private sealed class Dispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread { get; set; } = true;
            public bool TryPost(Action action) => throw new NotSupportedException();
            public void Post(Action action) => throw new NotSupportedException();
            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public Task<TResult> InvokeAsync<TResult>(Func<TResult> action,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }

        private sealed class GateTransport : ICloudSaveHttpTransport
        {
            private readonly TaskCompletionSource<UnityCloudSaveHttpTransport.Response> _completion =
                new TaskCompletionSource<UnityCloudSaveHttpTransport.Response>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            internal int Calls { get; private set; }

            public Task<UnityCloudSaveHttpTransport.Response> GetAsync(Uri uri, string accessToken,
                string environmentId, int maximumBytes, TimeSpan timeout, CancellationToken cancellationToken)
            {
                Calls++;
                return _completion.Task;
            }

            internal void Complete()
            {
                _completion.SetResult(new UnityCloudSaveHttpTransport.Response(
                    UnityCloudSaveHttpTransport.Error.None, 200,
                    System.Text.Encoding.UTF8.GetBytes("{\"results\":[],\"links\":{}}")));
            }
        }

        // DispatchProxy must inherit this nonsealed public type; the SDK is never initialized in these tests.
        public class AuthenticationProxy : DispatchProxy
        {
            internal readonly Dictionary<string, object> Values = new Dictionary<string, object>
            {
                ["IsSignedIn"] = true,
                ["IsAuthorized"] = true,
                ["IsExpired"] = false,
                ["PlayerId"] = "A",
                ["AccessToken"] = "synthetic-token"
            };
            private readonly Dictionary<string, Delegate> _events = new Dictionary<string, Delegate>();
            internal int Subscribers
            {
                get
                {
                    int count = 0;
                    foreach (Delegate handler in _events.Values)
                    {
                        count += handler?.GetInvocationList().Length ?? 0;
                    }
                    return count;
                }
            }

            internal void Raise(string name)
            {
                if (_events.TryGetValue(name, out Delegate handler) && handler != null)
                {
                    handler.DynamicInvoke(name == "PlayerIdChanged" ? new object[] { "B" } : new object[0]);
                }
            }

            protected override object Invoke(MethodInfo method, object[] args)
            {
                string name = method.Name;
                if (name.StartsWith("get_", StringComparison.Ordinal))
                {
                    return Values[name.Substring(4)];
                }
                bool isAdd = name.StartsWith("add_", StringComparison.Ordinal);
                bool isRemove = name.StartsWith("remove_", StringComparison.Ordinal);
                if (isAdd || isRemove)
                {
                    string eventName = name.Substring(isAdd ? 4 : 7);
                    _events.TryGetValue(eventName, out Delegate current);
                    _events[eventName] = isAdd ? Delegate.Combine(current, (Delegate)args[0]) :
                        Delegate.Remove(current, (Delegate)args[0]);
                    return null;
                }
                throw new InvalidOperationException("Unexpected SDK call: " + name);
            }
        }
    }
}
