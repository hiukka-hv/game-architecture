using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The Addressable assets one owner (the shell, a template or a project) ships, kept in that owner's folder so a
    /// package or a moved project brings them along. <see cref="AddressablesSync"/> registers every manifest's assets
    /// in the project's Addressables settings; an asset's address is its file name. A template marks the manifest of
    /// its examples <see cref="Examples"/>: they register in the template's own repository, never in a game that
    /// installs the template as a package, so a game's build carries only what it uses.
    /// </summary>
    [CreateAssetMenu(fileName = "AddressablesManifest", menuName = "Unity Architect/Addressables Manifest")]
    public sealed class AddressablesManifest : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [SerializeField]
            private UnityEngine.Object asset;

            [Tooltip("Addressables group, created when missing: Resident stays loaded, Scenes, Menu and Gameplay " +
                     "load with their scenes. A project may name a group of its own.")]
            [SerializeField]
            private string group = "Resident";

            public Entry(UnityEngine.Object asset, string group)
            {
                this.asset = asset;
                this.group = group;
            }

            public UnityEngine.Object Asset => asset;

            public string Group => group;
        }

        [SerializeField]
        private List<Entry> entries = new List<Entry>();

        [Tooltip("Examples a game copies, not content it runs: registered only while the manifest is in the " +
                 "project's Assets (the template's own repository), skipped when it comes from a package.")]
        [SerializeField]
        private bool examples;

        public IReadOnlyList<Entry> Entries => entries;

        public bool Examples => examples;

        internal void Replace(IEnumerable<Entry> replacement)
        {
            entries = new List<Entry>(replacement);
        }
    }
}
