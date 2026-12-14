using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Game.Editor
{
    /// <summary>
    /// Stops a build whose Addressables differ from the manifests, for example after a missed sync, or whose feature
    /// sets use a template's examples from the package.
    /// </summary>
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

            var examples = TemplateExampleReferences.Find();
            if (examples.Count > 0)
            {
                throw new BuildFailedException(
                    "The game uses a template's examples from the package; a game's build does not carry them. " +
                    "Copy each into the game's folder and point at the copy.\n" + string.Join("\n", examples));
            }
        }
    }
}
