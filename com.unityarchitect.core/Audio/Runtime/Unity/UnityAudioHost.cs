using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Audio
{
    /// <summary>Scene component that owns the audio sources used by the Unity audio backend.</summary>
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
        private readonly List<(AudioSource Source, GameObject Owner)> _sfxSources = new List<(AudioSource Source, GameObject Owner)>();
        private bool _initialized;

        internal int PrewarmedSfxSources => prewarmedSfxSources;
        internal int RetainedSfxSources => retainedSfxSources;

        public AudioSource MusicSource
        {
            get
            {
                EnsureInitialized();
                EnsureMusicSourceValid();
                return _musicSource;
            }
        }

        public void Initialize()
        {
            if (_initialized)
            {
                EnsureMusicSourceValid();
                return;
            }

            ValidateConfiguration();
            AudioSource source = null;
            try
            {
                source = gameObject.AddComponent<AudioSource>();
                ConfigureSource(source);
                source.loop = true;
                _musicSource = source;
                _initialized = true;
            }
            catch (Exception initializationFailure)
            {
                RollbackCreation(source, initializationFailure);
                throw;
            }
        }

        public void ValidateConfiguration()
        {
            if (prewarmedSfxSources < 0)
            {
                throw new InvalidOperationException("Prewarmed SFX source count cannot be negative.");
            }

            if (retainedSfxSources < prewarmedSfxSources)
            {
                throw new InvalidOperationException("Retained SFX source count must be greater than or equal to the prewarmed count.");
            }
        }

        public AudioSource CreateSfxSource()
        {
            EnsureInitialized();
            PruneDestroyedSources();

            GameObject sourceObject = null;
            try
            {
                sourceObject = new GameObject("SfxSource");
                sourceObject.transform.SetParent(transform, false);
                AudioSource source = sourceObject.AddComponent<AudioSource>();
                ConfigureSource(source);
                source.loop = false;
                _sfxSources.Add((source, sourceObject));
                return source;
            }
            catch (Exception creationFailure)
            {
                RollbackCreation(sourceObject, creationFailure);
                throw;
            }
        }

        public void DestroySfxSource(AudioSource source)
        {
            PruneDestroyedSources();
            for (int index = 0; index < _sfxSources.Count; index++)
            {
                if (_sfxSources[index].Source != source || source == null)
                {
                    continue;
                }

                DestroyOwnedSourceAt(index);
                return;
            }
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
            int owned = 0;
            foreach (var entry in _sfxSources)
            {
                AudioSource source = entry.Source;
                if (source == null)
                {
                    continue;
                }

                owned++;
                if (source.isPlaying)
                {
                    playing++;
                }

                if (!source.gameObject.activeSelf)
                {
                    idle++;
                }
            }

            return $"SFX playing {playing} / retained idle {idle} / owned {owned}";
        }

        private void PruneDestroyedSources()
        {
            for (int index = _sfxSources.Count - 1; index >= 0; index--)
            {
                if (_sfxSources[index].Source == null)
                {
                    DestroyOwnedSourceAt(index);
                }
            }
        }

        private void DestroyOwnedSourceAt(int index)
        {
            // Retain the child object reference even if its AudioSource component is destroyed.
            GameObject owner = _sfxSources[index].Owner;
            if (owner != null)
            {
                owner.SetActive(false);
                DestroyOwnedObject(owner);
            }

            _sfxSources.RemoveAt(index);
        }

        private static void RollbackCreation(UnityEngine.Object target, Exception creationFailure)
        {
            try
            {
                DestroyOwnedObject(target);
            }
            catch (Exception cleanupFailure)
            {
                throw new AggregateException("Audio source creation and rollback failed.", creationFailure, cleanupFailure);
            }
        }

        private static void DestroyOwnedObject(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                DestroyImmediate(target);
                return;
            }
#endif

            Destroy(target);
        }

        internal static void ConfigureSource(AudioSource source)
        {
            source.playOnAwake = false;
            source.ignoreListenerPause = false;
            source.spatialBlend = 0f;
            source.volume = 1f;
            source.pitch = 1f;
            source.enabled = true;
        }

        private void EnsureInitialized()
        {
            if (!_initialized)
            {
                throw new InvalidOperationException("Unity audio host has not been initialized.");
            }
        }

        private void EnsureMusicSourceValid()
        {
            if (_musicSource == null)
            {
                throw new InvalidOperationException("The audio host has no valid music source.");
            }
        }
    }
}
