using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Audio
{
    [DisallowMultipleComponent]
    internal sealed class UnityAudioHost : MonoBehaviour
    {
        private AudioSource _musicSource;
        private bool _initialized;

        public AudioSource MusicSource
        {
            get
            {
                EnsureInitialized();

                return _musicSource;
            }
        }

        public void Initialize()
        {
            if (_initialized)
            {
                throw new InvalidOperationException(
                    "Unity audio host has already been initialized.");
            }

            _musicSource =
                gameObject.AddComponent<AudioSource>();

            ConfigureSource(_musicSource);

            _musicSource.loop = true;

            _initialized = true;
        }

        public AudioSource CreateSfxSource()
        {
            EnsureInitialized();

            GameObject sourceObject =
                new GameObject("SfxSource");

            sourceObject.transform.SetParent(
                transform,
                false);

            AudioSource source =
                sourceObject.AddComponent<AudioSource>();

            ConfigureSource(source);

            source.loop = false;

            return source;
        }

        public void DestroySfxSource(
            AudioSource source)
        {
            if (source == null)
            {
                return;
            }

            Destroy(source.gameObject);
        }

        private static void ConfigureSource(
            AudioSource source)
        {
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 1f;
            source.pitch = 1f;
        }

        private void EnsureInitialized()
        {
            if (!_initialized)
            {
                throw new InvalidOperationException(
                    "Unity audio host has not been initialized.");
            }
        }
    }
}