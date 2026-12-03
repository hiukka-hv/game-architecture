using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Audio.Tests
{
    public sealed partial class AudioMusicPlayerTests
    {
        [Test]
        public async Task CurrentMusicKey_TracksPlayingTrack()
        {
            Assert.That(_audio.CurrentMusicKey, Is.Null);

            await _audio.PlayMusicAsync(FirstKey);
            Assert.That(_audio.CurrentMusicKey, Is.EqualTo(FirstKey));

            await _audio.PlayMusicAsync(SecondKey);
            Assert.That(_audio.CurrentMusicKey, Is.EqualTo(SecondKey));

            await _audio.StopMusicAsync();
            Assert.That(_audio.CurrentMusicKey, Is.Null);
        }

        [Test]
        public async Task PlayMusic_WhenSameKeyIsPlaying_KeepsTrackAndUpdatesVolumeAndLoop()
        {
            await _audio.PlayMusicAsync(FirstKey, new MusicPlayOptions(1f, 0f, true));

            await _audio.PlayMusicAsync(FirstKey, new MusicPlayOptions(0.5f, 0f, false));

            Assert.That(_resources.Handles.Count, Is.EqualTo(1));
            Assert.That(_resources.Handles[0].ReleaseCount, Is.Zero);
            Assert.That(_source.loop, Is.False);
            Assert.That(_source.volume, Is.EqualTo(0.5f).Within(0.001f));
        }

        [Test]
        public async Task PlayMusic_WhenSameKeyWasStopped_LoadsAgain()
        {
            await _audio.PlayMusicAsync(FirstKey);
            await _audio.StopMusicAsync();

            await _audio.PlayMusicAsync(FirstKey);

            Assert.That(_resources.Handles.Count, Is.EqualTo(2));
            Assert.That(_audio.CurrentMusicKey, Is.EqualTo(FirstKey));
        }
    }
}
