using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Text;
using Cysharp.Threading.Tasks;
using Game.Loading;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Time;

namespace Game.ApplicationRouting
{
    internal sealed partial class ApplicationRouteNavigator
    {
        private sealed class NavigationTiming
        {
            private readonly Stopwatch _clock = Stopwatch.StartNew();
            private readonly StringBuilder _stages = new StringBuilder(192);
            private string _stage;
            private long _stageStartedMs;
            private long _coveredStartedMs;
            private long _coveredMs;

            public void Begin(string stage)
            {
                long now = _clock.ElapsedMilliseconds;
                if (_stage != null)
                {
                    _stages.Append(' ').Append(_stage).Append("Ms=")
                        .Append(now - _stageStartedMs);
                }
                _stage = stage;
                _stageStartedMs = now;
            }

            public void Covered()
            {
                _coveredStartedMs = _clock.ElapsedMilliseconds;
            }

            public void Revealing()
            {
                _coveredMs += _clock.ElapsedMilliseconds - _coveredStartedMs;
            }

            public string Summary(string from, string to, string outcome)
            {
                string lastStage = _stage;
                Begin(null);
                long coveredMs = outcome == "completed" ? _coveredMs : -1;
                return $"[NavigationTiming] {from}->{to} outcome={outcome} " +
                    $"totalMs={_clock.ElapsedMilliseconds} coveredMs={coveredMs} " +
                    $"lastStage={lastStage}{_stages}";
            }
        }

        private sealed class RouteState
        {
            public ApplicationRoute Route { get; }

            public List<IApplicationRouteLease> Leases { get; } =
                new List<IApplicationRouteLease>();

            /// <summary>Leases of <see cref="IApplicationRouteContentLoader"/>; released after the scene unloads.</summary>
            public List<IApplicationRouteLease> ContentLeases { get; } = new List<IApplicationRouteLease>();

            public bool OwnsLeases => Leases.Count > 0 || ContentLeases.Count > 0;

            public bool IsPrepared { get; set; }

            public bool IsReleasing { get; set; }

            public List<Exception> CleanupFailures { get; set; } = new List<Exception>();

            public Exception PendingCleanupFailure { get; set; }

            public RouteState(ApplicationRoute route)
            {
                Route = route;
            }
        }

        private sealed class RouteSceneLoadingProgress : IProgress<float>
        {
            private readonly ApplicationRoutingConfig _config;
            private readonly ILoadingFlow _loading;
            private readonly string _messageKey;

            public RouteSceneLoadingProgress(ApplicationRoutingConfig config, ILoadingFlow loading, string messageKey)
            {
                _config = config;
                _loading = loading;
                _messageKey = messageKey;
            }

            public void Report(float value)
            {
                _loading.ReportProgress(_config.ScaleNavigationSceneProgress(value), _messageKey);
            }
        }
    }
}
