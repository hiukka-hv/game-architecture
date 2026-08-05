using System;

namespace UnityArchitect.Systems.UINavigation
{
    public enum UINavigationLayer
    {
        Screen = 0,
        Popup = 1
    }

    public enum UINavigationOperation
    {
        Initial = 0,
        Push = 1,
        Replace = 2,
        Pop = 3,
        Present = 4,
        Dismiss = 5,
        Pause = 6,
        Resume = 7
    }

    public enum UIPopupPresentationMode
    {
        Stack = 0,
        ReplaceCurrent = 1,
        DismissAll = 2,
        Enqueue = 3
    }

    public readonly struct UINavigationRequest
    {
        public string Route { get; }
        public object Payload { get; }

        public UINavigationRequest(
            string route,
            object payload = null)
        {
            Route = UINavigationRoute.Require(route);
            Payload = payload;
        }
    }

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
                throw new ArgumentOutOfRangeException(
                    nameof(order),
                    order,
                    "Navigation order cannot be negative.");
            }

            Request = request;
            Layer = layer;
            Operation = operation;
            Order = order;
        }
    }

    internal static class UINavigationRoute
    {
        public static string Require(string route)
        {
            if (string.IsNullOrWhiteSpace(route))
            {
                throw new ArgumentException(
                    "Navigation route cannot be null, empty, or whitespace.",
                    nameof(route));
            }

            if (char.IsWhiteSpace(route[0]) ||
                char.IsWhiteSpace(route[route.Length - 1]))
            {
                throw new ArgumentException(
                    "Navigation route cannot start or end with whitespace.",
                    nameof(route));
            }

            return route;
        }
    }
}
