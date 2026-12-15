using System;

namespace Game.Shop
{
    /// <summary>
    /// What a Shop popup opens with: the tracking placement of the button that opened it, such as the coin counter
    /// or a coin button the player could not afford. Immutable.
    /// </summary>
    public sealed class ShopRequest
    {
        public ShopRequest(string placement)
        {
            if (string.IsNullOrWhiteSpace(placement))
            {
                throw new ArgumentException("A placement is required.", nameof(placement));
            }

            Placement = placement;
        }

        public string Placement { get; }
    }
}
