using System.Collections.Generic;
using UnityArchitect.Systems.Tutorial;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Tutorial
{
    /// <summary>The tutorials a game registers at start. Adding one is adding an asset to the list.</summary>
    [CreateAssetMenu(menuName = "Unity Architect/Tutorial/Catalog", fileName = "TutorialCatalog")]
    public sealed class TutorialCatalog : ScriptableObject
    {
        [SerializeField] private List<TutorialDefinitionAsset> tutorials = new List<TutorialDefinitionAsset>();

        public IReadOnlyList<TutorialDefinitionAsset> Tutorials => tutorials;

        public void RegisterAll(ITutorialService service)
        {
            foreach (TutorialDefinitionAsset tutorial in tutorials)
            {
                if (tutorial != null)
                {
                    service.Register(tutorial.CreateDefinition());
                }
            }
        }
    }
}
