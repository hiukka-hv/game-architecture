using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Foundation.Editor
{
    public static class StarterAuthoringRecoveryProof
    {
        public static void Run()
        {
            int previousCount = EditorBuildSettings.scenes.Length;
            foreach (string failedStage in new[] { "scene-saved", "before-bootstrap-save" })
            {
                bool failed = false;
                try
                {
                    StarterAuthoring.Create(stage =>
                    {
                        if (stage == failedStage)
                        {
                            throw new InvalidOperationException("Injected starter creation failure");
                        }
                    });
                }
                catch (InvalidOperationException exception)
                {
                    if (exception.Message != "Injected starter creation failure")
                    {
                        throw;
                    }

                    failed = true;
                }

                if (!failed || Directory.Exists("Assets/Game/Configs") ||
                    Directory.Exists("Assets/Game/Scenes") || Directory.Exists("Assets/AddressableAssetsData") ||
                    EditorBuildSettings.scenes.Length != previousCount)
                {
                    throw new InvalidOperationException("Starter rollback did not preserve the fresh consumer.");
                }
            }

            StarterAuthoring.Create();
            Debug.Log("[FoundationStarter] Recovery proof passed twice; retry created the starter.");
        }
    }
}
