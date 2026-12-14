using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Lifecycle;

namespace UnityArchitect.Platforms.Unity.Scene
{
    // Configuration validation of the root, its participants and service installers.
    public sealed partial class UnitySceneRoot
    {
        private void ValidateConfiguration(UnitySceneServiceScope serviceScope)
        {
            if (lifecycleParticipants == null)
            {
                throw new InvalidOperationException(
                    $"Scene root '{name}' lifecycle participant " +
                    "collection is null.");
            }

            ValidateServiceInstallers(serviceScope);

            HashSet<MonoBehaviour> uniqueParticipants =
                new HashSet<MonoBehaviour>();

            for (int index = 0;
                 index < lifecycleParticipants.Length;
                 index++)
            {
                MonoBehaviour participant =
                    lifecycleParticipants[index];

                if (participant == null)
                {
                    throw new InvalidOperationException(
                        $"Scene root '{name}' contains a null " +
                        $"lifecycle participant at index {index}.");
                }

                if (!(participant is IScopeLifecycleParticipant))
                {
                    throw new InvalidOperationException(
                        $"Scene root '{name}' lifecycle participant " +
                        $"'{participant.GetType().FullName}' must implement " +
                        $"{nameof(IScopeLifecycleParticipant)}.");
                }

                if (!uniqueParticipants.Add(participant))
                {
                    throw new InvalidOperationException(
                        $"Scene root '{name}' contains lifecycle participant " +
                        $"'{participant.name}' more than once.");
                }

                if (!participant.transform.IsChildOf(transform) &&
                    participant.gameObject != gameObject)
                {
                    throw new InvalidOperationException(
                        $"Lifecycle participant '{participant.name}' does " +
                        "not belong " +
                        $"to scene root '{name}'.");
                }
            }
        }

        private IScopeLifecycleParticipant GetLifecycleParticipant(int index)
        {
            return (IScopeLifecycleParticipant)
                lifecycleParticipants[index];
        }

        private void ValidateServiceInstallers(UnitySceneServiceScope serviceScope)
        {
            UnitySceneServiceInstaller[] installers =
                transform.GetComponentsInChildren<
                    UnitySceneServiceInstaller>(true);

            if (installers.Length == 0)
            {
                return;
            }

            if (serviceScope == null)
            {
                throw new InvalidOperationException(
                    $"Scene root '{name}' contains service installers but " +
                    "does not contain a scene service scope.");
            }

            for (int index = 0;
                 index < installers.Length;
                 index++)
            {
                Transform installerTransform =
                    installers[index].transform;

                if (installerTransform != serviceScope.transform &&
                    !installerTransform.IsChildOf(
                        serviceScope.transform))
                {
                    throw new InvalidOperationException(
                        $"Scene service installer '{installers[index].GetType().FullName}' " +
                        $"must be placed under service scope '{serviceScope.name}'.");
                }
            }
        }
    }
}
