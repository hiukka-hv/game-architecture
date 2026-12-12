using UnityEngine;

namespace Game.Menu
{
    /// <summary>Sends the app to the background, the platform's behavior for back at a root screen.</summary>
    /// <remarks>
    /// Android expects the system back action on the root screen to leave the
    /// app without terminating it. Other platforms have no system back, so the
    /// call does nothing there.
    /// </remarks>
    internal static class AndroidTaskBackground
    {
        public static void Move()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                activity.Call<bool>("moveTaskToBack", true);
            }
#endif
        }
    }
}
