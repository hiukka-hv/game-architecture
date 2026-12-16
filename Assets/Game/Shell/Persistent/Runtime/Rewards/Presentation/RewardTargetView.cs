using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Presentation;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// Where rewards of one kind land when it is not a currency counter, such as a booster button: rewards fly to it
    /// and its optional amount counts up as they land. Bind it with a <see cref="RewardTargetPresenterBinder"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RewardTargetView : MonoBehaviour, IPresenterView
    {
        [SerializeField, RewardKind]
        private string kind = string.Empty;

        [Tooltip("Where rewards fly to, such as the button's icon; empty uses this object.")]
        [SerializeField]
        private RectTransform anchor;

        [Tooltip("Optional; shows the amount held and counts up as rewards land. It must implement IUiTextContent.")]
        [SerializeField]
        private MonoBehaviour amountText;

        public string Kind => kind;

        public RectTransform Anchor => this == null || !isActiveAndEnabled ? null
            : anchor != null ? anchor : (RectTransform)transform;

        public void ShowAmount(long amount)
        {
            (amountText as IUiTextContent)?.SetLiteralText(amount.ToString());
        }

        public void ValidateConfiguration()
        {
            RewardItem.RequireKind(kind);
            if (amountText != null && !(amountText is IUiTextContent))
            {
                throw new System.InvalidOperationException(
                    $"Reward target '{name}' needs an amount text that implements {nameof(IUiTextContent)}.");
            }
        }
    }
}
