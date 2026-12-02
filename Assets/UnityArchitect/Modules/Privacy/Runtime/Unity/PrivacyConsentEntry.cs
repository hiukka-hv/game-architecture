using System;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy
{
    [Serializable]
    public sealed class PrivacyConsentEntry
    {
        [SerializeField]
        private string id;

        public string Id => id;

        internal PrivacyConsentDefinition CreateDefinition()
        {
            return new PrivacyConsentDefinition(id);
        }

        internal void Validate()
        {
            PrivacyPurposeId.Require(id, nameof(id));
        }
    }
}
