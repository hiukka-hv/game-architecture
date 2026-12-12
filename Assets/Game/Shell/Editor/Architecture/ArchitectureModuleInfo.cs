using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Editor
{
    [Serializable]
    internal sealed class ArchitectureModuleInfo
    {
        [SerializeField]
        private string typeName;

        [SerializeField]
        private string displayName;

        [SerializeField]
        private string layer;

        [SerializeField]
        private string assembly;

        [SerializeField]
        private string dependencyStatus;

        [SerializeField]
        private string[] dependencies;

        public string TypeName => typeName;
        public string DisplayName => displayName;
        public string Layer => layer;
        public string Assembly => assembly;
        public string DependencyStatus => dependencyStatus;
        public IReadOnlyList<string> Dependencies => dependencies;

        public ArchitectureModuleInfo(
            string typeName,
            string displayName,
            string layer,
            string assembly,
            string dependencyStatus,
            string[] dependencies)
        {
            this.typeName = typeName;
            this.displayName = displayName;
            this.layer = layer;
            this.assembly = assembly;
            this.dependencyStatus = dependencyStatus;
            this.dependencies = dependencies ?? Array.Empty<string>();
        }
    }
}
