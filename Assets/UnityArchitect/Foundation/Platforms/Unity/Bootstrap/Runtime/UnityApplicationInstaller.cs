using UnityEngine;
using UnityArchitect.Core.Application;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    /// <summary>Contributes services and modules to the application composition.</summary>
    public abstract class UnityApplicationInstaller : MonoBehaviour
    {
        public abstract void Install(
            ApplicationBuilder builder,
            UnityApplicationContext context);
    }
}