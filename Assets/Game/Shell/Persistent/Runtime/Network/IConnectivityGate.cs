using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Network;

namespace Game.Persistent.Network
{
    public interface IConnectivityGate
    {
        public enum AccessDecision
        {
            Allowed = 0,
            Degraded = 1,
            Blocked = 2
        }

        public readonly struct AccessResult
        {
            public AccessDecision Decision { get; }
            public ConnectivitySnapshot Snapshot { get; }
            public string Detail { get; }

            public bool IsAllowed => Decision != AccessDecision.Blocked;

            public AccessResult(
                AccessDecision decision,
                ConnectivitySnapshot snapshot,
                string detail = null)
            {
                Decision = decision;
                Snapshot = snapshot;
                Detail = detail ?? string.Empty;
            }
        }

        ConnectivitySnapshot Current { get; }

        event Action<ConnectivitySnapshot> Changed;

        AccessResult Evaluate(
            ConnectivityAccessPolicy policy,
            ConnectivitySnapshot snapshot);

        Task<AccessResult> EvaluateAsync(
            ConnectivityAccessPolicy policy,
            CancellationToken cancellationToken = default);
    }
}
