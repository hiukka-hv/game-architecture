using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        [Serializable]
        public sealed class EvidenceEntry
        {
            public EvidenceEntry(
                string id,
                string title,
                string documentationUrl,
                string applicability,
                string verifiedDate)
            {
                Id = id;
                Title = title;
                DocumentationUrl = documentationUrl;
                Applicability = applicability;
                VerifiedDate = verifiedDate;
            }

            public string Id { get; }
            public string Title { get; }
            public string DocumentationUrl { get; }
            public string Applicability { get; }
            public string VerifiedDate { get; }
        }
    }
}
