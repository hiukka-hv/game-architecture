using System;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Lifecycle;

namespace UnityArchitect.Platforms.Unity.Resource.Tests
{
    /// <summary>Low-memory unloading is throttled and stops when the unloader is disposed.</summary>
    public sealed class UnityLowMemoryAssetUnloaderTests
    {
        [Test]
        public void LowMemory_WhenRaisedRepeatedly_UnloadsAtMostOncePerInterval()
        {
            FakeLifecycle lifecycle = new FakeLifecycle();
            float now = 100f;
            int unloads = 0;

            using (new UnityLowMemoryAssetUnloader(lifecycle, () => now, () => unloads++))
            {
                lifecycle.RaiseLowMemory();
                lifecycle.RaiseLowMemory();
                now += UnityLowMemoryAssetUnloader.MinimumIntervalSeconds - 1f;
                lifecycle.RaiseLowMemory();
                Assert.That(unloads, Is.EqualTo(1));

                now += 1f;
                lifecycle.RaiseLowMemory();
                Assert.That(unloads, Is.EqualTo(2));
            }

            Assert.That(lifecycle.LowMemorySubscribers, Is.Zero);
            lifecycle.RaiseLowMemory();
            Assert.That(unloads, Is.EqualTo(2));
        }

        [Test]
        public void Construct_WithoutLifecycle_StaysInactive()
        {
            int unloads = 0;

            using (new UnityLowMemoryAssetUnloader(null, () => 0f, () => unloads++))
            {
            }

            Assert.That(unloads, Is.Zero);
        }

        private sealed class FakeLifecycle : IUnityLifecycle
        {
            private Action _lowMemory;

            public int LowMemorySubscribers =>
                _lowMemory?.GetInvocationList().Length ?? 0;

            public bool HasFocus => true;
            public bool IsPaused => false;
            public bool IsQuitting => false;
            public event Action Updated { add { } remove { } }
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action<bool> PauseChanged { add { } remove { } }
            public event Action Quitting { add { } remove { } }

            public event Action LowMemory
            {
                add => _lowMemory += value;
                remove => _lowMemory -= value;
            }

            public void RaiseLowMemory()
            {
                _lowMemory?.Invoke();
            }
        }
    }
}
