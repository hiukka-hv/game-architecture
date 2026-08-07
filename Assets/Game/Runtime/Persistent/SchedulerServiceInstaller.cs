using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Timing;
using UnityArchitect.Systems.Scheduling;

namespace Game.Persistent
{
    [UnityEngine.AddComponentMenu(
        "Game/Persistent Services/Scheduler")]
    [UnityEngine.DisallowMultipleComponent]
    public sealed class SchedulerServiceInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        [Min(1)]
        private int maxCallbacksPerUpdate =
            SchedulerOptions.DefaultMaxCallbacksPerUpdate;

        protected override void ValidateConfiguration()
        {
            if (maxCallbacksPerUpdate <= 0)
            {
                throw new InvalidOperationException(
                    "Scheduler callback budget must be greater than zero.");
            }
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services.AddUnityScheduling(
                new SchedulerOptions(maxCallbacksPerUpdate));
        }
    }
}
