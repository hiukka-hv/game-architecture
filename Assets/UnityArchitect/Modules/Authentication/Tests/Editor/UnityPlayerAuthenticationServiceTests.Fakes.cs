using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Unity.Services.Authentication;
using UnityArchitect.Platforms.Unity.Authentication;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;
using Outcome = UnityArchitect.Systems.Authentication.PlayerAuthenticationOutcome;

namespace UnityArchitect.Authentication.Tests
{
    public sealed partial class UnityPlayerAuthenticationServiceTests
    {
        private UnityPlayerAuthenticationService Resumable(Store store, string environment = "environment")
            => new UnityPlayerAuthenticationService(_sdk, _dispatcher, "project", () => environment,
                new[] { _provider }, store);

        private async Task<Store> SavedAsync()
        {
            Store store = new Store();
            UnityPlayerAuthenticationService service = Resumable(store);
            await service.SignInAsync(_provider.Id);
            await service.CloseAsync();
            return store;
        }

        private sealed class Store : UnityPlayerAuthenticationService.ISessionStore
        {
            internal PlayerAuthenticationSession Session;
            public PlayerAuthenticationSession Load() => Session;
            public void Save(PlayerAuthenticationSession session) => Session = session;
            public void Clear() => Session = null;
        }

        private UnityPlayerAuthenticationService Create() => new UnityPlayerAuthenticationService(
            _sdk, _dispatcher, "project", "environment", new[] { _provider });

        public static TaskCompletionSource<bool> NewGate() => new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public static async Task UntilAsync(Func<bool> condition)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (!condition() && watch.Elapsed < TimeSpan.FromSeconds(5))
            {
                await Task.Delay(1);
            }
            Assert.That(condition(), Is.True, "The owned operation did not reach the expected state.");
        }

        public static async Task ExpectFailureAsync(Task task)
        {
            try
            {
                await task;
                Assert.Fail("Expected an explicit failure.");
            }
            catch (InvalidOperationException)
            {
            }
        }

        public sealed class Dispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread { get; set; } = true;
            public bool TryPost(Action action) => throw new NotSupportedException();
            public void Post(Action action) => throw new NotSupportedException();
            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                action();
                return Task.CompletedTask;
            }
            public Task<T> InvokeAsync<T>(Func<T> action, CancellationToken cancellationToken = default)
                => Task.FromResult(action());
        }

        // Public/nonsealed is required by DispatchProxy. This SDK never initializes or calls the network.
        public class AuthenticationProxy : DispatchProxy
        {
            public readonly Dictionary<string, object> Values = new Dictionary<string, object>
            {
                ["IsSignedIn"] = false, ["IsAuthorized"] = false, ["IsExpired"] = false,
                ["PlayerId"] = "A", ["AccessToken"] = "synthetic", ["SessionTokenExists"] = false
            };
            private readonly Dictionary<string, Delegate> _events = new Dictionary<string, Delegate>();
            public Func<Task> Exchange;
            public int ExchangeCalls;
            public int Restores;
            public bool CreateAccount;
            public Func<Task> Restore;
            public int SignOutCalls;
            public bool LastClearCredentials;
            public int Subscribers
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

            public void Authenticate(string subject = "A")
            {
                Values["PlayerId"] = subject;
                Values["IsSignedIn"] = true;
                Values["IsAuthorized"] = true;
                Values["SessionTokenExists"] = true;
                Raise("SignedIn");
            }

            public void Raise(string name)
            {
                if (_events.TryGetValue(name, out Delegate handler))
                {
                    handler?.DynamicInvoke(name == "PlayerIdChanged" ? new object[] { "B" } : Array.Empty<object>());
                }
            }

            protected override object Invoke(MethodInfo method, object[] args)
            {
                string name = method.Name;
                if (name.StartsWith("get_", StringComparison.Ordinal))
                {
                    return Values[name.Substring(4)];
                }
                bool add = name.StartsWith("add_", StringComparison.Ordinal);
                bool remove = name.StartsWith("remove_", StringComparison.Ordinal);
                if (add || remove)
                {
                    string eventName = name.Substring(add ? 4 : 7);
                    _events.TryGetValue(eventName, out Delegate current);
                    _events[eventName] = add ? Delegate.Combine(current, (Delegate)args[0]) :
                        Delegate.Remove(current, (Delegate)args[0]);
                    return null;
                }
                if (name == "SignInAnonymouslyAsync")
                {
                    Restores++;
                    CreateAccount = ((SignInOptions)args[0]).CreateAccount;
                    if (Restore != null)
                    {
                        return Restore();
                    }
                    Authenticate((string)Values["PlayerId"]);
                    return Task.CompletedTask;
                }
                if (name == "SignInWithUnityAsync")
                {
                    ExchangeCalls++;
                    if (Exchange != null)
                    {
                        return Exchange();
                    }
                    Authenticate();
                    return Task.CompletedTask;
                }
                if (name == "SignOut")
                {
                    SignOutCalls++;
                    LastClearCredentials = (bool)args[0];
                    Values["IsSignedIn"] = false;
                    Values["IsAuthorized"] = false;
                    if (LastClearCredentials)
                    {
                        Values["SessionTokenExists"] = false;
                    }
                    Raise("SignedOut");
                    return null;
                }
                throw new InvalidOperationException("Unexpected SDK method: " + name);
            }
        }

        private sealed class Provider : IUnityAuthenticationSignInProvider
        {
            private readonly AuthenticationProxy _proxy;
            internal string Name = "test.provider";
            internal string Subject = "A";
            internal TaskCompletionSource<bool> Gate;
            internal Action AfterSignIn;
            internal bool ShouldFail;
            internal bool FailCleanup;
            internal bool RetainPending;
            internal int SignIns;
            internal int Closes;

            internal Provider(AuthenticationProxy proxy) => _proxy = proxy;
            public string Id => Name;
            public bool HasPendingWork { get; private set; }
            public bool RequiresRecovery => false;

            public async Task SignInAsync(IAuthenticationService authentication, CancellationToken cancellationToken)
            {
                SignIns++;
                HasPendingWork = true;
                if (Gate != null)
                {
                    await Gate.Task;
                }
                HasPendingWork = RetainPending;
                if (ShouldFail)
                {
                    throw new InvalidOperationException("Synthetic private response.");
                }
                _proxy.Authenticate(Subject);
                AfterSignIn?.Invoke();
            }

            public Task SignOutAsync()
            {
                if (FailCleanup)
                {
                    throw new InvalidOperationException("Synthetic cleanup failure.");
                }
                return Task.CompletedTask;
            }

            public Task CloseAsync()
            {
                Closes++;
                if (HasPendingWork)
                {
                    throw new InvalidOperationException("Still pending.");
                }
                return Task.CompletedTask;
            }
        }
    }
}
