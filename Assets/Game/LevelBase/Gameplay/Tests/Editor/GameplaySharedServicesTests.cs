using System;
using System.Collections.Generic;
using Game.Gameplay;
using NUnit.Framework;
using UnityArchitect.Core.DependencyInjection;

namespace Game.Tests.Gameplay
{
    public sealed class GameplaySharedServicesTests
    {
        [Test]
        public void Shared_FindsAServiceOfThePersistentScene_WhenTheApplicationHasNone()
        {
            var service = new Marker();
            var app = new Services { [typeof(ISharedServiceProvider)] = new SharedServices { [typeof(Marker)] = service } };

            Assert.That(GameplayFeatureInstaller.Shared<Marker>(app), Is.SameAs(service));
        }

        [Test]
        public void Shared_PrefersTheApplicationsOwnService()
        {
            var own = new Marker();
            var app = new Services
            {
                [typeof(Marker)] = own,
                [typeof(ISharedServiceProvider)] = new SharedServices { [typeof(Marker)] = new Marker() },
            };

            Assert.That(GameplayFeatureInstaller.Shared<Marker>(app), Is.SameAs(own));
            Assert.That(GameplayFeatureInstaller.Shared<Marker>(new Services()), Is.Null);
        }

        private sealed class Marker
        {
        }

        private class Services : Dictionary<Type, object>, IServiceProvider
        {
            public object GetService(Type serviceType) => TryGetValue(serviceType, out object value) ? value : null;
        }

        private sealed class SharedServices : Services, ISharedServiceProvider
        {
        }
    }
}
