using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Audio
{
    internal sealed class UnityAudioSourcePool : IDisposable
    {
        private readonly UnityAudioHost _host;
        private readonly Stack<AudioSource> _availableSources;
        private readonly int _retainedCapacity;
        private bool _disposed;

        public UnityAudioSourcePool(
            UnityAudioHost host)
        {
            _host = host
                ?? throw new ArgumentNullException(nameof(host));

            _retainedCapacity = host.RetainedSfxSources;
            _availableSources =
                new Stack<AudioSource>(_retainedCapacity);

            try
            {
                for (int index = 0;
                     index < host.PrewarmedSfxSources;
                     index++)
                {
                    AudioSource source =
                        host.CreateSfxSource();

                    ResetSource(source);
                    source.gameObject.SetActive(false);
                    _availableSources.Push(source);
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public AudioSource Rent()
        {
            ThrowIfDisposed();

            AudioSource source = null;

            while (_availableSources.Count > 0 &&
                   source == null)
            {
                source = _availableSources.Pop();
            }

            if (source == null)
            {
                source = _host.CreateSfxSource();
            }

            source.gameObject.SetActive(true);
            return source;
        }

        public void Return(
            AudioSource source)
        {
            if (source == null)
            {
                return;
            }

            ResetSource(source);

            if (_disposed ||
                _availableSources.Count >= _retainedCapacity)
            {
                _host.DestroySfxSource(source);
                return;
            }

            source.gameObject.SetActive(false);
            _availableSources.Push(source);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            while (_availableSources.Count > 0)
            {
                AudioSource source =
                    _availableSources.Pop();

                if (source != null)
                {
                    _host.DestroySfxSource(source);
                }
            }
        }

        private static void ResetSource(
            AudioSource source)
        {
            source.Stop();
            source.clip = null;
            source.loop = false;
            source.volume = 1f;
            source.pitch = 1f;
            source.transform.localPosition = Vector3.zero;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(UnityAudioSourcePool));
            }
        }
    }
}
