using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Flow;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Systems.Resource;
using UnityEngine;

namespace Game.Tests
{
    public sealed class GameFontProfileTests
    {
        // A game's own profile is used as is: the shell's fonts are never loaded and stay out of the build.
        [Test]
        public async Task LoadAsync_WithASuppliedProfile_LoadsNothing()
        {
            LocalizedFontProfile supplied = ScriptableObject.CreateInstance<LocalizedFontProfile>();
            var resources = new Resources(null);
            try
            {
                var profile = new GameFontProfile(supplied, "LocalizedFontProfile");

                await profile.LoadAsync(resources, CancellationToken.None);

                Assert.That(profile.Current, Is.SameAs(supplied));
                Assert.That(resources.Loads, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(supplied);
            }
        }

        [Test]
        public async Task LoadAsync_WithoutASuppliedProfile_LoadsTheAddressAndReleasesItOnDispose()
        {
            LocalizedFontProfile shell = ScriptableObject.CreateInstance<LocalizedFontProfile>();
            var serialized = new UnityEditor.SerializedObject(shell);
            serialized.FindProperty("defaultFont").objectReferenceValue = TMPro.TMP_Settings.defaultFontAsset;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var resources = new Resources(shell);
            var profile = new GameFontProfile(null, "LocalizedFontProfile");
            try
            {
                await profile.LoadAsync(resources, CancellationToken.None);

                Assert.That(profile.Current, Is.SameAs(shell));
                Assert.That(resources.LastKey, Is.EqualTo("LocalizedFontProfile"));
                profile.Dispose();
                Assert.That(resources.Released, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(shell);
            }
        }

        [Test]
        public async Task LoadAsync_WhenTheAddressLoadsNothing_ReleasesTheHandleAndThrows()
        {
            var resources = new Resources(null);
            var profile = new GameFontProfile(null, "LocalizedFontProfile");

            Assert.ThrowsAsync<InvalidOperationException>(() => profile.LoadAsync(resources, CancellationToken.None));

            Assert.That(resources.Loads, Is.EqualTo(1));
            Assert.That(resources.LastKey, Is.EqualTo("LocalizedFontProfile"));
            Assert.That(resources.Released, Is.EqualTo(1), "A failed load releases its handle.");
            Assert.That(profile.Current, Is.Null);
            await Task.CompletedTask;
        }

        private sealed class Resources : IResourceService
        {
            private readonly LocalizedFontProfile _value;

            public Resources(LocalizedFontProfile value)
            {
                _value = value;
            }

            public int Loads { get; private set; }
            public int Released { get; private set; }
            public string LastKey { get; private set; }

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(
                string key, CancellationToken cancellationToken = default)
            {
                Loads++;
                LastKey = key;
                return Task.FromResult<IResourceHandle<TResource>>(new Handle<TResource>(key, (TResource)(object)_value,
                    () => Released++));
            }

            public Task<bool> ExistsAsync<TResource>(string key, CancellationToken cancellationToken = default) =>
                Task.FromResult(true);
        }

        private sealed class Handle<TResource> : IResourceHandle<TResource>
        {
            private readonly Action _release;

            public Handle(string key, TResource value, Action release)
            {
                Key = key;
                Value = value;
                _release = release;
            }

            public string Key { get; }
            public Type ResourceType => typeof(TResource);
            public bool IsReleased { get; private set; }
            public TResource Value { get; }
            object IResourceHandle.Value => Value;

            public void Release()
            {
                if (!IsReleased)
                {
                    IsReleased = true;
                    _release();
                }
            }

            public void Dispose() => Release();
        }
    }
}
