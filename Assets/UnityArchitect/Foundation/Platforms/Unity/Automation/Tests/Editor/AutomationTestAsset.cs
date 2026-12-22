using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor.Tests
{
    public sealed class AutomationTestAsset : ScriptableObject
    {
        public enum Mode
        {
            First,
            Second
        }

        public int count;
        public float speed;
        public bool enabled;
        public string label;
        public Mode mode;
        public Color tint;
        public Vector2 offset;
        public AutomationTestAsset other;
        public List<AutomationTestAsset> items = new List<AutomationTestAsset>();
    }
}
