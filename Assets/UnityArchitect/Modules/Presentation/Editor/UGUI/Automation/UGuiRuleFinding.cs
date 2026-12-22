using System;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor
{
    [Serializable]
    internal sealed class UGuiRuleFinding
    {
        public string code;
        public string path;
        public string issue;

        public UGuiRuleFinding(string code, string path, string issue)
        {
            this.code = code;
            this.path = path;
            this.issue = issue;
        }
    }
}
