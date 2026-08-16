using System.Runtime.CompilerServices;
using System.Threading;
using UnityEngine;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.Events.Tests")]

namespace UnityArchitect.Platforms.Unity.Events
{
    internal static class ScriptableRuntimeSession
    {
        private static int _generation = 1;

        public static int Generation =>
            Volatile.Read(ref _generation);

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void BeginRuntimeSession()
        {
            Interlocked.Increment(ref _generation);
        }

        internal static void BeginNewSessionForTests()
        {
            Interlocked.Increment(ref _generation);
        }
    }
}
