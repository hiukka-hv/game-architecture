using System;

namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// Information about the navigation step a target takes part in.
    /// </summary>
    public readonly struct UINavigationContext
    {
        public UINavigationRequest Request { get; }
        public UINavigationLayer Layer { get; }
        public UINavigationOperation Operation { get; }
        public int Order { get; }

        public UINavigationContext(
            UINavigationRequest request,
            UINavigationLayer layer,
            UINavigationOperation operation,
            int order)
        {
            if (order < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(order), order, "Navigation order cannot be negative.");
            }

            Request = request;
            Layer = layer;
            Operation = operation;
            Order = order;
        }
    }
}
