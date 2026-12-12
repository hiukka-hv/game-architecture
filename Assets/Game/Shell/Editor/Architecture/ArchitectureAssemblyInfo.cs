using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Editor
{
    [Serializable]
    internal sealed class ArchitectureAssemblyInfo
    {
        [SerializeField]
        private string name;

        [SerializeField]
        private bool editorOnly;

        [SerializeField]
        private int sourceCount;

        [SerializeField]
        private string[] references;

        public string Name => name;
        public bool EditorOnly => editorOnly;
        public int SourceCount => sourceCount;
        public IReadOnlyList<string> References => references;

        public ArchitectureAssemblyInfo(
            string name,
            bool editorOnly,
            int sourceCount,
            string[] references)
        {
            this.name = name;
            this.editorOnly = editorOnly;
            this.sourceCount = sourceCount;
            this.references = references ?? Array.Empty<string>();
        }
    }
}
