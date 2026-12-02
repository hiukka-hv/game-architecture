using System;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    // Provider packages implement this bridge without coupling base Privacy
    // to any vendor SDK settings type.
    public abstract class PrivacyPrimaryCmpEditorAdapter
    {
        public abstract Type ProviderType { get; }

        public abstract string DisplayName { get; }

        public abstract void ApplyActiveState(bool isActive);

        public abstract bool TryValidateActiveState(bool shouldBeActive, out string error);
    }
}
