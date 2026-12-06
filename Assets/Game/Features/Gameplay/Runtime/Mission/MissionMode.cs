using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Time;

namespace Game.Gameplay
{
    /// <summary>
    /// The sample mode: spawns the player, reads movement input and runs a mission session over the loaded level;
    /// a completed mission snapshot reports the outcome. Settings come from <see cref="MissionModeConfig"/>.
    /// Main thread only; one session at a time.
    /// </summary>
    [Serializable]
    public sealed class MissionMode : LevelMode
    {
        [NonSerialized] private Attempt _attempt;

        // Mission results open from MissionNotificationCoordinator with the mission's own payload.
        public override bool ShowsResultPopup => false;

        public override bool HasPendingCleanup => _attempt?.Player != null;

        public override async Task PrepareAsync(LevelSession session, CancellationToken cancellationToken)
        {
            var config = session.GetService<MissionModeConfig>();
            var resources = session.GetService<IUnityResourceService>();
            var missions = session.GetService<MissionSessionFactory>();
            var attempt = new Attempt(missions, session.Services?.GetService(typeof(ILogService)) as ILogService);
            _attempt = attempt;

            attempt.Player = await resources.InstantiateHandleAsync(
                config.PlayerAddress, session.Scene.PlayerRoot, false, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            attempt.Motor = attempt.Player.Instance.GetComponent<GameplayPlayerMotor>()
                ?? throw new InvalidOperationException(
                    $"Gameplay player '{config.PlayerAddress}' requires {nameof(GameplayPlayerMotor)}.");
            attempt.Input = new GameplayInputReader(
                session.GetService<IInputService>(), config.InputMapId, config.MoveActionId);
            attempt.Motor.Initialize(attempt.Input, session.GetService<IUnityLifecycle>(),
                session.GetService<IGameClock>(), session.Scene.MovementBounds, config.PlayerSpeed);
            attempt.Motor.ResetPosition();

            attempt.Mission = await missions.CreateAsync(
                session.Scene, attempt.Motor, attempt.Input, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            await attempt.Mission.StartAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            missions.SetActive(attempt.Mission);
            attempt.Subscription = config.MissionSnapshotChannel.Subscribe(
                snapshot => attempt.OnSnapshot(session, snapshot));
        }

        public override async Task ReleaseAsync(LevelSession session)
        {
            Attempt attempt = _attempt;
            if (attempt == null)
            {
                return;
            }

            await attempt.ReleaseAsync();
            if (attempt.Player == null)
            {
                _attempt = null;
                attempt.ThrowTerminalFailures();
            }
        }

        // Everything one attempt owns. Mission, motor and input are released once; a player instance whose
        // release stays pending is kept for the next release, and earlier failures are reported once it is done.
        private sealed class Attempt
        {
            private readonly MissionSessionFactory _missions;
            private readonly ILogService _logging;
            private readonly List<Exception> _terminalFailures = new List<Exception>();
            private bool _singleAttemptReleased;

            public Attempt(MissionSessionFactory missions, ILogService logging)
            {
                _missions = missions;
                _logging = logging;
            }

            public IUnityResourceInstanceHandle Player { get; set; }
            public GameplayPlayerMotor Motor { get; set; }
            public GameplayInputReader Input { get; set; }
            public MissionSession Mission { get; set; }
            public IDisposable Subscription { get; set; }

            public void OnSnapshot(LevelSession session, MissionSnapshot snapshot)
            {
                if (!snapshot.IsCompleted)
                {
                    return;
                }

                if (snapshot.IsSuccessful)
                {
                    _ = ReportWinAsync(session);
                }
                else
                {
                    session.ReportLose();
                }
            }

            public async Task ReleaseAsync()
            {
                if (!_singleAttemptReleased)
                {
                    _singleAttemptReleased = true;
                    await ReleaseSingleAttemptAsync();
                }

                IUnityResourceInstanceHandle player = Player;
                if (player == null)
                {
                    return;
                }

                Exception failure = null;
                try
                {
                    player.Release();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }

                if (!player.IsReleased)
                {
                    var failures = new List<Exception>(_terminalFailures)
                    {
                        failure ?? new InvalidOperationException(
                            $"Gameplay resource instance '{player.Key}' still owns cleanup.")
                    };
                    throw new AggregateException("Gameplay content cleanup remains pending.", failures);
                }

                Player = null;
                if (failure != null)
                {
                    _terminalFailures.Add(failure);
                }
            }

            public void ThrowTerminalFailures()
            {
                if (_terminalFailures.Count > 0)
                {
                    throw new AggregateException("Gameplay content cleanup failed.", _terminalFailures);
                }
            }

            private async Task ReleaseSingleAttemptAsync()
            {
                Subscription?.Dispose();
                Subscription = null;
                MissionSession mission = Mission;
                Mission = null;
                if (mission != null)
                {
                    Try(() => _missions.ClearActive(mission));
                    try
                    {
                        await mission.StopAsync();
                    }
                    catch (Exception exception)
                    {
                        _terminalFailures.Add(exception);
                    }
                }

                Try(() => Motor?.Dispose());
                Try(() => Input?.Dispose());
                Motor = null;
                Input = null;
            }

            private void Try(Action action)
            {
                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    _terminalFailures.Add(exception);
                }
            }

            private async Task ReportWinAsync(LevelSession session)
            {
                try
                {
                    await session.ReportWinAsync();
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception exception)
                {
                    _logging?.Error("Saving level progress failed; the win stays pending.", exception);
                }
            }
        }
    }
}
