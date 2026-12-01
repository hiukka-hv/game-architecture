using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Audio.Tests
{
    public sealed class AudioHostTests
    {
        private GameObject _hostObject;
        private UnityAudioHost _host;
        private GameObject _foreignObject;

        [SetUp]
        public void SetUp()
        {
            _hostObject = new GameObject(nameof(AudioHostTests));
            _host = _hostObject.AddComponent<UnityAudioHost>();
            _foreignObject = null;
        }

        [TearDown]
        public void TearDown()
        {
            if (_hostObject != null)
            {
                UnityEngine.Object.DestroyImmediate(_hostObject);
            }

            if (_foreignObject != null)
            {
                UnityEngine.Object.DestroyImmediate(_foreignObject);
            }
        }

        [Test]
        public void Initialize_CreatesConfiguredMusicSource()
        {
            _host.Initialize();

            AudioSource source = _host.MusicSource;
            Assert.That(source.gameObject, Is.SameAs(_hostObject));
            Assert.That(source.loop, Is.True);
            Assert.That(source.playOnAwake, Is.False);
            Assert.That(source.spatialBlend, Is.Zero);
            Assert.That(source.volume, Is.EqualTo(1f));
        }

        [Test]
        public void Initialize_Repeatedly_KeepsSingleMusicSource()
        {
            _host.Initialize();
            AudioSource source = _host.MusicSource;
            _host.Initialize();

            Assert.That(_host.MusicSource, Is.SameAs(source));
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.EqualTo(1));
        }

        [Test]
        public void Initialize_PreservesExistingAudioSource()
        {
            AudioSource existing = _hostObject.AddComponent<AudioSource>();
            existing.volume = 0.25f;
            _host.Initialize();

            Assert.That(_host.MusicSource, Is.Not.SameAs(existing));
            Assert.That(existing.volume, Is.EqualTo(0.25f));
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.EqualTo(2));
        }

        [TestCase(-1, 0)]
        [TestCase(2, 1)]
        public void Initialize_InvalidConfiguration_DoesNotCreateSource(int prewarmed, int retained)
        {
            using (SerializedObject serialized = new SerializedObject(_host))
            {
                serialized.FindProperty("prewarmedSfxSources").intValue = prewarmed;
                serialized.FindProperty("retainedSfxSources").intValue = retained;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            Assert.Throws<InvalidOperationException>(() => _host.Initialize());
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.Zero);
        }

        [Test]
        public void MusicSource_Destroyed_RejectsAccessAndReinitialization()
        {
            _host.Initialize();
            UnityEngine.Object.DestroyImmediate(_host.MusicSource);

            Assert.Throws<InvalidOperationException>(() => { AudioSource source = _host.MusicSource; });
            Assert.Throws<InvalidOperationException>(() => _host.Initialize());
            Assert.That(_hostObject.GetComponents<AudioSource>().Length, Is.Zero);
        }

        [Test]
        public void CreateSfxSource_RegistersConfiguredChild()
        {
            _host.Initialize();
            AudioSource source = _host.CreateSfxSource();

            Assert.That(source.transform.parent, Is.SameAs(_hostObject.transform));
            Assert.That(source.loop, Is.False);
            Assert.That(source.playOnAwake, Is.False);
            Assert.That(_host.DescribeSources(), Does.Contain("owned 1"));
        }

        [Test]
        public void DestroySfxSource_DestroysOnlyOwnedChild()
        {
            _host.Initialize();
            AudioSource first = _host.CreateSfxSource();
            AudioSource second = _host.CreateSfxSource();
            GameObject firstObject = first.gameObject;
            _host.DestroySfxSource(first);

            Assert.That(firstObject == null, Is.True);
            Assert.That(second != null, Is.True);
            Assert.That(_host.DescribeSources(), Does.Contain("owned 1"));
        }

        [Test]
        public void DestroySfxSource_RepeatedCalls_AreIdempotent()
        {
            _host.Initialize();
            AudioSource source = _host.CreateSfxSource();
            _host.DestroySfxSource(source);
            _host.DestroySfxSource(source);
            _host.DestroySfxSource(null);

            Assert.That(_hostObject.transform.childCount, Is.Zero);
            Assert.That(_host.DescribeSources(), Does.Contain("owned 0"));
        }

        [Test]
        public void DestroySfxSource_ForeignHostSource_IsPreserved()
        {
            _host.Initialize();
            _foreignObject = new GameObject("ForeignAudioHost");
            UnityAudioHost foreignHost = _foreignObject.AddComponent<UnityAudioHost>();
            foreignHost.Initialize();
            AudioSource foreign = foreignHost.CreateSfxSource();

            _host.DestroySfxSource(foreign);

            Assert.That(foreign != null, Is.True);
            Assert.That(foreignHost.DescribeSources(), Does.Contain("owned 1"));
        }

        [Test]
        public void DestroySfxSource_MusicSource_IsPreserved()
        {
            _host.Initialize();
            AudioSource music = _host.MusicSource;
            _host.DestroySfxSource(music);

            Assert.That(_host.MusicSource, Is.SameAs(music));
            Assert.That(_hostObject != null, Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CreateSfxSource_PrunesDestroyedOwnership(bool componentOnly)
        {
            _host.Initialize();
            AudioSource source = _host.CreateSfxSource();
            GameObject child = source.gameObject;
            if (componentOnly)
            {
                UnityEngine.Object.DestroyImmediate(source);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(child);
            }

            Assert.That(_host.DescribeSources(), Does.Contain("owned 0"));
            AudioSource replacement = _host.CreateSfxSource();

            Assert.That(child == null, Is.True);
            Assert.That(replacement != null, Is.True);
            Assert.That(_hostObject.transform.childCount, Is.EqualTo(1));
            Assert.That(_host.DescribeSources(), Does.Contain("owned 1"));
        }
    }
}
