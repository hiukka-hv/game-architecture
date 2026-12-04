using System;
using System.Collections.Generic;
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
        /// <summary>The resources a preparation has acquired so far; ownership moves to the lease on success.</summary>
        private sealed class OwnedContent
        {
            public IResourceHandle<GameObject> PreloadHandle { get; set; }
            public IUnityResourceInstanceHandle LevelHandle { get; set; }
            public IUnityResourceInstanceHandle PlayerHandle { get; set; }
            public GameplayInputReader InputReader { get; set; }
            public GameplayPlayerMotor PlayerMotor { get; set; }
            public MissionSession MissionSession { get; set; }

            public void ReleasePreload()
            {
                IResourceHandle<GameObject> completedPreload = PreloadHandle;
                PreloadHandle = null;
                completedPreload.Release();
            }

            public GameplayRouteLease CreateLease(MissionSessionFactory missionSessions)
            {
                var lease = new GameplayRouteLease(
                    LevelHandle,
                    PlayerHandle,
                    InputReader,
                    PlayerMotor,
                    MissionSession,
                    missionSessions);
                LevelHandle = null;
                PlayerHandle = null;
                InputReader = null;
                PlayerMotor = null;
                MissionSession = null;
                return lease;
            }

            public async UniTask<List<Exception>> ReleaseAsync(MissionSessionFactory missionSessions)
            {
                var failures = new List<Exception>();
                MissionSession missionSession = MissionSession;

                if (missionSession != null)
                {
                    TryRelease(() => missionSessions.ClearActive(missionSession), failures);

                    try
                    {
                        await missionSession.StopAsync();
                    }
                    catch (Exception exception)
                    {
                        failures.Add(exception);
                    }
                }

                TryRelease(() => PlayerMotor?.Dispose(), failures);
                TryRelease(() => InputReader?.Dispose(), failures);
                TryRelease(() => PlayerHandle?.Release(), failures);
                TryRelease(() => LevelHandle?.Release(), failures);
                TryRelease(() => PreloadHandle?.Release(), failures);
                return failures;
            }
        }
    }
}
