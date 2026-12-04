using UnityEngine;

namespace UnityArchitect.Platforms.Unity.EditorUi
{
    /// <summary>Shared spacing, sizes and widths for editor UI, in pixels.</summary>
    public static class EditorUiMetrics
    {
        public const float OuterPadding = 8f;
        public const float SectionSpacing = 6f;
        public const float InnerSpacing = 4f;
        public const float InlineSpacing = 2f;
        public const float ToolbarHeight = 24f;
        public const float ControlHeight = 20f;
        public const float PrimaryActionHeight = 26f;
        public const float CompactActionWidth = 64f;
        public const float StandardActionWidth = 88f;
        public const float ButtonHorizontalPadding = 14f;
        public const float PropertyInlineMinimumWidth = 320f;
        public const float PropertyMinimumLabelWidth = 72f;
        public const float PropertyMaximumLabelWidth = 180f;
        public const float PropertyMinimumControlWidth = 96f;
        public const float ListSelectionBarWidth = 3f;
        public const float ListSingleLineHeight = 24f;
        public const float ListTwoLineHeight = 42f;
        public const float ListHorizontalPadding = 7f;
        public const float ListVerticalPadding = 3f;
        public const float ListMinimumPrimaryWidth = 72f;
        public const float ListMaximumBadgeWidth = 96f;
        public const float InspectorHorizontalMargin = 40f;
        public const float InspectorIndentWidth = 15f;
        public const float PageLabelWidth = 150f;
        public const float CardPadding = 8f;
        public const float HintIconSize = 16f;

        public static readonly Vector2 DefaultManagerMinSize =
            new Vector2(680f, 460f);
    }
}
