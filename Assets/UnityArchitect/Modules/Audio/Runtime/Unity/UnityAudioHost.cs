using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Audio
{
    [AddComponentMenu("Unity Architect/Audio/Audio Host")]
    [DisallowMultipleComponent]
    public sealed class UnityAudioHost : MonoBehaviour
    {
        [SerializeField]
        [Min(0)]
        private int prewarmedSfxSources = 8;

        [SerializeField]
        [Min(0)]
        private int retainedSfxSources = 16;

        private AudioSource _musicSource;
        private readonly System.Collections.Generic.List<AudioSource> _sfxSources =
            new System.Collections.Generic.List<AudioSource>();
        private bool _initialized;

        internal int PrewarmedSfxSources =>
            prewarmedSfxSources;

        internal int RetainedSfxSources =>
            retainedSfxSources;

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
                return;
            }

            ValidateConfiguration();

            _musicSource =
                gameObject.AddComponent<AudioSource>();

            ConfigureSource(_musicSource);

            _musicSource.loop = true;

            _initialized = true;
        }

        public void ValidateConfiguration()
        {
            if (prewarmedSfxSources < 0)
            {
                throw new InvalidOperationException(
                    "Prewarmed SFX source count cannot be negative.");
            }

            if (retainedSfxSources < prewarmedSfxSources)
            {
                throw new InvalidOperationException(
                    "Retained SFX source count must be greater than or " +
                    "equal to the prewarmed count.");
            }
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

            _sfxSources.Add(source);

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
            _sfxSources.Remove(source);
        }

        public string DescribePlayback()
        {
            return _musicSource == null || _musicSource.clip == null
                ? "No music loaded"
                : $"{_musicSource.clip.name} / " +
                  (_musicSource.isPlaying ? "Playing" : "Stopped") +
                  $" / {_musicSource.time:0.0}s / volume {_musicSource.volume:0.##}";
        }

        public string DescribeSources()
        {
            int playing = 0;
            int idle = 0;
            foreach (AudioSource source in _sfxSources)
            {
                if (source == null)
                {
                    continue;
                }
                if (source.isPlaying)
                {
                    playing++;
                }
                if (!source.gameObject.activeSelf)
                {
                    idle++;
                }
            }
            return $"SFX playing {playing} / retained idle {idle} / owned {_sfxSources.Count}";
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
