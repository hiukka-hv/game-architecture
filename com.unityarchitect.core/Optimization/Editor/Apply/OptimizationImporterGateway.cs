using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationImporterGateway
    {
        internal const int RestorePointSchemaVersion = 2;

        internal enum StoredValueSelection
        {
            Before,
            After
        }

        internal sealed class ResolvedImporter
        {
            public ResolvedImporter(
                string guid,
                string path,
                AssetImporter importer)
            {
                Guid = guid;
                Path = path;
                Importer = importer;
            }

            public string Guid { get; }
            public string Path { get; }
            public AssetImporter Importer { get; }
        }
    }
}
