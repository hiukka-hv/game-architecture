using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class CompositeAdvertisingAccessPolicy :
        IAdvertisingAccessPolicy,
        IAdvertisingOperationAccessPolicy,
        IAdvertisingAccessPolicyChangeSource
    {
        private readonly IAdvertisingAccessPolicy[] _policies;
        private int _disposed;

        public event Action Changed;

        public CompositeAdvertisingAccessPolicy(
            IReadOnlyList<IAdvertisingAccessPolicy> policies)
        {
            if (policies == null)
            {
                throw new ArgumentNullException(nameof(policies));
            }

            _policies = new IAdvertisingAccessPolicy[policies.Count];

            for (int index = 0; index < policies.Count; index++)
            {
                IAdvertisingAccessPolicy policy = policies[index]
                    ?? throw new ArgumentException(
                        $"Advertising access policy at index {index} is null.",
                        nameof(policies));

                for (int previous = 0; previous < index; previous++)
                {
                    if (ReferenceEquals(_policies[previous], policy))
                    {
                        throw new ArgumentException(
                            "Advertising access policies cannot be registered more than once.",
                            nameof(policies));
                    }
                }

                _policies[index] = policy;
            }

            var attempted = new List<IAdvertisingAccessPolicyChangeSource>();
            try
            {
                foreach (IAdvertisingAccessPolicy policy in _policies)
                {
                    if (policy is IAdvertisingAccessPolicyChangeSource source)
                    {
                        attempted.Add(source);
                        source.Changed += HandlePolicyChanged;
                    }
                }
            }
            catch (Exception exception)
            {
                System.Threading.Interlocked.Exchange(ref _disposed, 1);
                var failures = new List<Exception> { exception };
                for (int index = attempted.Count - 1; index >= 0; index--)
                {
                    IAdvertisingAccessPolicyChangeSource source = attempted[index];
                    TryCleanup(() => source.Changed -= HandlePolicyChanged, failures);
                }

                if (failures.Count > 1)
                {
                    throw new AggregateException("Advertising policy subscription failed.", failures);
                }

                throw;
            }
        }

        public AdvertisingAccessDecision Evaluate(
            AdvertisingPlacementDefinition placement)
        {
            return Evaluate(
                new AdvertisingAccessContext(
                    placement,
                    AdvertisingAccessOperation.Present));
        }

        public AdvertisingAccessDecision Evaluate(
            AdvertisingAccessContext context)
        {
            ThrowIfDisposed();

            for (int index = 0; index < _policies.Length; index++)
            {
                IAdvertisingAccessPolicy policy = _policies[index];
                AdvertisingAccessDecision decision =
                    policy is IAdvertisingOperationAccessPolicy operationPolicy
                        ? operationPolicy.Evaluate(context)
                        : policy.Evaluate(context.Placement);

                if (!decision.Allowed)
                {
                    return decision;
                }
            }

            return AdvertisingAccessDecision.Allow();
        }

        public void Dispose()
        {
            if (System.Threading.Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            var failures = new List<Exception>();

            for (int index = _policies.Length - 1; index >= 0; index--)
            {
                IAdvertisingAccessPolicy policy = _policies[index];

                if (policy is IAdvertisingAccessPolicyChangeSource source)
                {
                    TryCleanup(() => source.Changed -= HandlePolicyChanged, failures);
                }

                TryCleanup(policy.Dispose, failures);
            }

            Changed = null;
            if (failures.Count > 0)
            {
                throw new AggregateException("Advertising policy cleanup failed.", failures);
            }
        }

        private static void TryCleanup(Action action, List<Exception> failures)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        private void HandlePolicyChanged()
        {
            if (System.Threading.Volatile.Read(ref _disposed) == 0)
            {
                Changed?.Invoke();
            }
        }

        private void ThrowIfDisposed()
        {
            if (System.Threading.Volatile.Read(ref _disposed) != 0)
            {
                throw new ObjectDisposedException(
                    nameof(CompositeAdvertisingAccessPolicy));
            }
        }
    }
}
