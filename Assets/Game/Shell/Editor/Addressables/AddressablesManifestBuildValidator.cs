using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Game.Editor
{
    /// <summary>Stops a build whose Addressables differ from the manifests, for example after a missed sync.</summary>
    public sealed class AddressablesManifestBuildValidator : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var drift = AddressablesSync.FindDrift();
            if (drift.Count > 0)
            {
                throw new BuildFailedException(
                    "Addressables differ from the manifests; run Tools > Unity Architect > Sync Addressables.\n" +
                    string.Join("\n", drift));
            }
        }
    }
}
