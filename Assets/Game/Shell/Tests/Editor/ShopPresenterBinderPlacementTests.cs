using Game.Shop;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class ShopPresenterBinderPlacementTests
    {
        private GameObject _shop;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_shop);
        }

        [Test]
        public void UsePlacement_ReportsItUntilCleared()
        {
            _shop = new GameObject("Shop");
            ShopPresenterBinder binder = _shop.AddComponent<ShopPresenterBinder>();
            Assert.That(binder.Placement, Is.EqualTo("shop"), "without a popup request the field's placement");

            binder.UsePlacement("coin_plus_home");
            Assert.That(binder.Placement, Is.EqualTo("coin_plus_home"));

            binder.UsePlacement(null);
            Assert.That(binder.Placement, Is.EqualTo("shop"));
        }
    }
}
