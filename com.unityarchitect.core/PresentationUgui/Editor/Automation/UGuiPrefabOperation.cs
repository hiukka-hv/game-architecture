using System;
using UnityArchitect.Platforms.Unity.Automation.Editor;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor
{
    [Serializable]
    internal sealed class UGuiPrefabOperation
    {
        public string op;
        public string path;
        public string name;
        public string source;
        public string parent;
        public string index;
        public string component;
        public string anchorMin;
        public string anchorMax;
        public string pivot;
        public string anchoredPosition;
        public string sizeDelta;
        public UnityAutomationPropertyValue[] values;
    }
}
