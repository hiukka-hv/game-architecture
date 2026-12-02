using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Time;

namespace Game.Gameplay
{
    internal sealed partial class GameplayRouteContributor
    {
        private sealed class GameplayRouteLease :
            IApplicationRouteLease,
            IShutdownCleanupState
        {
            private readonly object _releaseLock = new object();
            private readonly List<Exception> _terminalFailures =
                new List<Exception>();
            private IUnityResourceInstanceHandle _level;
            private IUnityResourceInstanceHandle _player;
            private GameplayInputReader _inputReader;
            private GameplayPlayerMotor _playerMotor;
            private MissionSession _missionSession;
            private MissionSessionFactory _missionSessions;
            private Task _releaseTask;
            private bool _hasPendingCleanup;

            public GameplayRouteLease(
                IUnityResourceInstanceHandle level,
                IUnityResourceInstanceHandle player,
                GameplayInputReader inputReader,
                GameplayPlayerMotor playerMotor,
                MissionSession missionSession,
                MissionSessionFactory missionSessions)
            {
                _level = level
                    ?? throw new ArgumentNullException(nameof(level));
                _player = player
                    ?? throw new ArgumentNullException(nameof(player));
                _inputReader = inputReader
                    ?? throw new ArgumentNullException(nameof(inputReader));
                _playerMotor = playerMotor
                    ?? throw new ArgumentNullException(nameof(playerMotor));
                _missionSession = missionSession
                    ?? throw new ArgumentNullException(nameof(missionSession));
                _missionSessions = missionSessions
                    ?? throw new ArgumentNullException(nameof(missionSessions));
            }

            public bool HasPendingCleanup =>
                Volatile.Read(ref _hasPendingCleanup);

            public UniTask ReleaseAsync(
                CancellationToken cancellationToken = default)
            {
                // Cleanup owns completion; a caller cannot cancel resource release.
                // A completed attempt is restarted only for retained retry-safe handles.
                TaskCompletionSource<bool> completion;
                lock (_releaseLock)
                {
                    if (_releaseTask != null && (!_releaseTask.IsCompleted || !HasPendingCleanup))
                    {
                        return _releaseTask.AsUniTask();
                    }

                    completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _releaseTask = completion.Task;
                }

                _ = CompleteReleaseAsync(completion);
                return completion.Task.AsUniTask();
            }

            private async Task CompleteReleaseAsync(TaskCompletionSource<bool> completion)
            {
                try
                {
                    await ReleaseCoreAsync();
                    completion.TrySetResult(true);
                }
                catch (Exception exception)
                {
                    completion.TrySetException(exception);
                }
            }

            private async Task ReleaseCoreAsync()
            {
                // Mission, motor and input cleanup are single-attempt owners.
                // Their failures are terminal and stay reportable after a retry.
                if (_missionSessions != null)
                {
                    MissionSessionFactory missionSessions = _missionSessions;
                    MissionSession missionSession = _missionSession;
                    GameplayPlayerMotor playerMotor = _playerMotor;
                    GameplayInputReader inputReader = _inputReader;
                    _missionSessions = null;
                    _missionSession = null;
                    _playerMotor = null;
                    _inputReader = null;

                    var singleAttemptContent = new OwnedContent
                    {
                        MissionSession = missionSession,
                        PlayerMotor = playerMotor,
                        InputReader = inputReader
                    };
                    _terminalFailures.AddRange(await singleAttemptContent.ReleaseAsync(missionSessions));
                }

                // Reverse release stops at a pending handle and conservatively retains
                // earlier content, matching the application shutdown barrier.
                Exception pendingFailure = null;
                if (TryReleaseInstance(_player, out pendingFailure))
                {
                    _player = null;
                    if (TryReleaseInstance(_level, out pendingFailure))
                    {
                        _level = null;
                    }
                }

                Volatile.Write(ref _hasPendingCleanup, pendingFailure != null);
                if (pendingFailure != null)
                {
                    List<Exception> failures =
                        new List<Exception>(_terminalFailures);
                    failures.Add(pendingFailure);
                    throw new AggregateException(
                        "Gameplay content cleanup remains pending.",
                        failures);
                }

                if (_terminalFailures.Count > 0)
                {
                    throw new AggregateException(
                        "Gameplay content cleanup failed.",
                        _terminalFailures);
                }
            }

            private bool TryReleaseInstance(
                IUnityResourceInstanceHandle handle,
                out Exception pendingFailure)
            {
                pendingFailure = null;
                if (handle == null)
                {
                    return true;
                }

                try
                {
                    handle.Release();
                }
                catch (Exception exception)
                {
                    if (!handle.IsReleased)
                    {
                        pendingFailure = exception;
                        return false;
                    }

                    _terminalFailures.Add(exception);
                    return true;
                }

                if (!handle.IsReleased)
                {
                    pendingFailure = new InvalidOperationException(
                        $"Gameplay resource instance '{handle.Key}' still owns cleanup.");
                    return false;
                }

                return true;
            }
        }
    }
}
