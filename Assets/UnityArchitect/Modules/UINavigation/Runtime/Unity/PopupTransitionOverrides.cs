using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// The fields one popup sets for itself; every field left off follows the shared config, so a later change there
    /// still reaches this popup. Edited in the Inspector, one checkbox per field.
    /// </summary>
    [Serializable]
    public sealed class PopupTransitionOverrides
    {
        [SerializeField] internal bool overrideStyle;
        [SerializeField] internal bool overrideEnterDuration;
        [SerializeField] internal bool overrideExitDuration;
        [SerializeField] internal bool overrideFadeDuration;
        [SerializeField] internal bool overrideStartScale;
        [SerializeField] internal bool overrideOvershoot;
        [SerializeField] internal bool overrideExitScale;

        [SerializeField] internal PopupTransitionSettings values = PopupTransitionSettings.Default;

        public bool IsEmpty => !(overrideStyle || overrideEnterDuration || overrideExitDuration || overrideFadeDuration ||
                                 overrideStartScale || overrideOvershoot || overrideExitScale);

        /// <summary>The shared settings with this popup's fields put in.</summary>
        public PopupTransitionSettings Apply(PopupTransitionSettings shared) => shared.With(
            overrideStyle ? values.Style : (PopupTransitionStyle?)null,
            overrideEnterDuration ? values.EnterDuration : (float?)null,
            overrideExitDuration ? values.ExitDuration : (float?)null,
            overrideFadeDuration ? values.FadeDuration : (float?)null,
            overrideStartScale ? values.StartScale : (float?)null,
            overrideOvershoot ? values.Overshoot : (float?)null,
            overrideExitScale ? values.ExitScale : (float?)null);
    }
}
