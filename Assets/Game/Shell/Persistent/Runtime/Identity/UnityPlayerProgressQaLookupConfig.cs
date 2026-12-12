using System;
using UnityEngine;

namespace Game.Persistent
{
    /// <summary>Optional client routing only. QA access grants and capacity policy remain server-owned.</summary>
    [Serializable]
    public sealed class UnityPlayerProgressQaLookupConfig
    {
        [SerializeField]
        private string scriptName = string.Empty;

        public string ScriptName => scriptName;
        public bool IsConfigured => !string.IsNullOrEmpty(scriptName);

        public void Validate() => ValidateScriptName(scriptName, allowEmpty: true);

        internal static void ValidateScriptName(string value, bool allowEmpty = false)
        {
            if (allowEmpty && string.IsNullOrEmpty(value))
            {
                return;
            }
            if (string.IsNullOrEmpty(value) || value.Length > 50)
            {
                throw new InvalidOperationException("QA Cloud Code script name requires 1 to 50 characters.");
            }
            foreach (char character in value)
            {
                if (!(character >= 'a' && character <= 'z') && !(character >= 'A' && character <= 'Z') &&
                    !(character >= '0' && character <= '9') && character != '_' && character != '-')
                {
                    throw new InvalidOperationException("QA script name must contain letters, digits, '_' or '-'.");
                }
            }
        }
    }
}
