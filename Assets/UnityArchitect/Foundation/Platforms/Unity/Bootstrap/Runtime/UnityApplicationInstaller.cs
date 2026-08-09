using UnityEngine;
using UnityArchitect.Core.Application;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    public abstract class UnityApplicationInstaller : MonoBehaviour
    {
        public abstract void Install(
            ApplicationBuilder builder,
            UnityApplicationContext context);
    }
}