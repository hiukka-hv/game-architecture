using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Resource;

namespace UnityArchitect.Platforms.Unity.Resource.Tests
{
    [TestFixture]
    public sealed class UnityResourceServiceTests
    {
        [Test]
        public void Module_WhenInspected_DeclaresDependenciesAndValidatesServices()
        {
            UnityResourceModule module = new UnityResourceModule();

            Assert.That(module.Dependencies, Does.Contain(typeof(ResourceModule)));
            Assert.That(module.Dependencies, Does.Contain(typeof(UnityMainThreadModule)));
            Assert.That(() => module.ConfigureServices(null), Throws.ArgumentNullException);
        }
    }
}
