using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Timing;

namespace Game.Persistent
{
    [UnityEngine.AddComponentMenu(
        "Game/Persistent Services/Scheduler")]
    [UnityEngine.DisallowMultipleComponent]
    public sealed class SchedulerServiceInstaller :
        UnitySceneServiceInstaller
    {
        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services.AddUnityScheduling();
        }
    }
}
