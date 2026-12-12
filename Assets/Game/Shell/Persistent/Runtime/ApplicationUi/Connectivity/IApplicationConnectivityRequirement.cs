using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Persistent.Network;

namespace Game.Persistent.ApplicationUi.Connectivity
{
    internal interface IApplicationConnectivityRequirement
    {
        bool IsVisible { get; }
        bool IsChecking { get; }

        event Action Changed;

        UniTask WaitUntilAllowedAsync(
            ConnectivityAccessPolicy policy,
            CancellationToken cancellationToken = default);

        UniTask RetryAsync();
    }
}
