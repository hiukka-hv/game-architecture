using System;
using TMPro;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// uGUI text that implements <see cref="IUiTextContent"/>.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/UGUI/Text Content")]
    [DisallowMultipleComponent]
    public sealed class UGuiTextContent :
        MonoBehaviour,
        IUiTextContent
    {
        [SerializeField]
        private TMP_Text target;

        public TMP_Text Target => target;

        public void ValidateConfiguration()
        {
            EnsureTarget();
        }

        public void SetLiteralText(string value)
        {
            EnsureTarget();
            target.text = value ?? string.Empty;
        }

        private void Reset()
        {
            target = GetComponent<TMP_Text>();
        }

        private void EnsureTarget()
        {
            if (target == null)
            {
                target = GetComponent<TMP_Text>();
            }

            if (target == null)
            {
                throw new InvalidOperationException(
                    $"UGUI text content '{name}' requires a TMP text target.");
            }
        }
    }
}
