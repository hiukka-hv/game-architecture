using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    [Serializable]
    public abstract class ScriptableReferenceBase
    {
        [SerializeField]
        private ScriptableReferenceMode mode =
            ScriptableReferenceMode.Constant;

        public ScriptableReferenceMode Mode => mode;

        protected void SetMode(ScriptableReferenceMode value)
        {
            mode = value;
        }
    }
}
