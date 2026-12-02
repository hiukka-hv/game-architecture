using System;
using System.Runtime.ExceptionServices;
using UnityEngine;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Audio
{
    internal sealed partial class UnitySfxPlayer
    {
        private sealed class ResidentSfxClip
        {
            private readonly IResourceHandle<AudioClip> _handle;
            private bool _bankOwned = true;
            private int _borrowCount;
            private bool _released;

            public ResidentSfxClip(IResourceHandle<AudioClip> handle)
            {
                _handle = handle ?? throw new ArgumentNullException(nameof(handle));
            }

            public string Key => _handle.Key;
            public Type ResourceType => _handle.ResourceType;
            public AudioClip Value => _handle.Value;

            public IResourceHandle<AudioClip> Borrow()
            {
                if (!_bankOwned)
                {
                    throw new InvalidOperationException("A retired SFX clip cannot be borrowed.");
                }

                BorrowedClipHandle lease = new BorrowedClipHandle(this);
                _borrowCount++;
                return lease;
            }

            public void ReleaseBankOwnership()
            {
                if (!_bankOwned)
                {
                    return;
                }

                _bankOwned = false;
                ReleaseIfUnowned();
            }

            public void ReleaseBorrow()
            {
                _borrowCount--;
                ReleaseIfUnowned();
            }

            private void ReleaseIfUnowned()
            {
                if (_bankOwned || _borrowCount != 0 || _released)
                {
                    return;
                }

                _released = true;
                _handle.Release();
            }
        }

        private sealed class BorrowedClipHandle : IResourceHandle<AudioClip>
        {
            private readonly ResidentSfxClip _resident;
            private bool _released;

            public BorrowedClipHandle(ResidentSfxClip resident)
            {
                _resident = resident;
            }

            public string Key => _resident.Key;
            public Type ResourceType => _resident.ResourceType;
            public bool IsReleased => _released;
            public AudioClip Value => IsReleased ? null : _resident.Value;
            object IResourceHandle.Value => Value;

            public void Release()
            {
                if (_released)
                {
                    return;
                }

                _released = true;
                _resident.ReleaseBorrow();
            }

            public void Dispose()
            {
                Release();
            }
        }
    }
}
