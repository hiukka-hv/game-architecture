using System.Runtime.ExceptionServices;
using UnityEngine;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Audio
{
    internal sealed partial class UnitySfxPlayer
    {
        private sealed class PlayAttempt
        {
            public PlayAttempt(IResourceHandle<AudioClip> handle)
            {
                Handle = handle;
            }

            public IResourceHandle<AudioClip> Handle { get; set; }
            public AudioSource Source { get; set; }
            public SfxPlayback Playback { get; set; }
        }
    }
}
