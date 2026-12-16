using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.Lifecycle;

namespace UnityArchitect.Platforms.Unity.Scene
{
    public sealed partial class UnitySceneRoot
    {
        private UnitySceneContentMount[] _contentMounts;
        private MonoBehaviour[] _authoredParticipants;

        /// <summary>Mounts config-chosen content and appends its participants after the authored ones.</summary>
        private void MountContent(IServiceProvider applicationServices)
        {
            _contentMounts = transform.GetComponentsInChildren<UnitySceneContentMount>(true);
            if (_contentMounts.Length == 0)
            {
                return;
            }

            _authoredParticipants = lifecycleParticipants;
            List<MonoBehaviour> participants = new List<MonoBehaviour>(lifecycleParticipants);

            foreach (UnitySceneContentMount mount in _contentMounts)
            {
                GameObject instance = mount.Mount(applicationServices);
                if (!mount.ParticipatesInLifecycle)
                {
                    continue;
                }

                foreach (MonoBehaviour behaviour in instance.GetComponents<MonoBehaviour>())
                {
                    if (behaviour is IScopeLifecycleParticipant)
                    {
                        participants.Add(behaviour);
                    }
                }
            }

            lifecycleParticipants = participants.ToArray();
        }

        private void UnmountContent()
        {
            if (_contentMounts == null)
            {
                return;
            }

            for (int index = _contentMounts.Length - 1; index >= 0; index--)
            {
                if (_contentMounts[index] != null)
                {
                    _contentMounts[index].Unmount();
                }
            }

            if (_authoredParticipants != null)
            {
                lifecycleParticipants = _authoredParticipants;
            }

            _contentMounts = null;
            _authoredParticipants = null;
        }
    }
}
