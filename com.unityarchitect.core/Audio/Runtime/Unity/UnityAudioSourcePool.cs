using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Audio
{
    internal sealed class UnityAudioSourcePool : IDisposable
    {
        private readonly UnityAudioHost _host;
        private readonly List<AudioSource> _availableSources;
        private readonly int _retainedCapacity;
        private bool _disposed;

        public UnityAudioSourcePool(UnityAudioHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _retainedCapacity = host.RetainedSfxSources;
            _availableSources = new List<AudioSource>(_retainedCapacity);

            try
            {
                for (int index = 0; index < host.PrewarmedSfxSources; index++)
                {
                    Return(_host.CreateSfxSource());
                }
            }
            catch (Exception initializationFailure)
            {
                try
                {
                    Dispose();
                }
                catch (Exception cleanupFailure)
                {
                    throw new AggregateException("Audio source pool initialization and cleanup failed.", initializationFailure, cleanupFailure);
                }

                throw;
            }
        }

        public AudioSource Rent()
        {
            ThrowIfDisposed();
            AudioSource source = null;
            while (_availableSources.Count > 0)
            {
                int index = _availableSources.Count - 1;
                source = _availableSources[index];
                _availableSources.RemoveAt(index);
                if (source != null)
                {
                    break;
                }

                _host.DestroySfxSource(source);
            }

            if (source == null)
            {
                source = _host.CreateSfxSource();
            }

            try
            {
                source.gameObject.SetActive(true);
                if (source == null)
                {
                    throw new InvalidOperationException("The rented audio source was destroyed during activation.");
                }

                return source;
            }
            catch (Exception activationFailure)
            {
                DestroyAfterFailure(source, activationFailure);
                throw;
            }
        }

        public void Return(AudioSource source)
        {
            if (ReferenceEquals(source, null))
            {
                return;
            }

            if (source == null)
            {
                _host.DestroySfxSource(source);
                return;
            }

            bool retain;
            try
            {
                ResetSource(source);
                if (!_disposed)
                {
                    PruneDestroyedSources();
                }

                retain = !_disposed && _availableSources.Count < _retainedCapacity;
                if (retain)
                {
                    source.gameObject.SetActive(false);
                    if (source == null)
                    {
                        throw new InvalidOperationException("The returned audio source was destroyed during deactivation.");
                    }

                    _availableSources.Add(source);
                }
            }
            catch (Exception returnFailure)
            {
                DestroyAfterFailure(source, returnFailure);
                throw;
            }

            if (!retain)
            {
                _host.DestroySfxSource(source);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            List<Exception> exceptions = null;
            while (_availableSources.Count > 0)
            {
                int index = _availableSources.Count - 1;
                AudioSource source = _availableSources[index];
                _availableSources.RemoveAt(index);
                try
                {
                    _host.DestroySfxSource(source);
                }
                catch (Exception exception)
                {
                    if (exceptions == null)
                    {
                        exceptions = new List<Exception>();
                    }

                    exceptions.Add(exception);
                }
            }

            if (exceptions != null)
            {
                throw new AggregateException("Audio source pool cleanup failed.", exceptions);
            }
        }

        private void PruneDestroyedSources()
        {
            for (int index = _availableSources.Count - 1; index >= 0; index--)
            {
                AudioSource source = _availableSources[index];
                if (source != null)
                {
                    continue;
                }

                _availableSources.RemoveAt(index);
                _host.DestroySfxSource(source);
            }
        }

        private void DestroyAfterFailure(AudioSource source, Exception operationFailure)
        {
            try
            {
                _host.DestroySfxSource(source);
            }
            catch (Exception cleanupFailure)
            {
                throw new AggregateException("Audio source operation and cleanup failed.", operationFailure, cleanupFailure);
            }
        }

        private static void ResetSource(AudioSource source)
        {
            source.Stop();
            source.clip = null;
            source.loop = false;
            UnityAudioHost.ConfigureSource(source);
            source.transform.localPosition = Vector3.zero;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UnityAudioSourcePool));
            }
        }
    }
}
