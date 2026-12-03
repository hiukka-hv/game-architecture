using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Input;

namespace UnityArchitect.Platforms.Unity.Input.Tests
{
    [TestFixture]
    public sealed class InputServiceTests
    {
        private IApplication _application;

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            _application = null;
        }

        [Test]
        public void Lookup_WhenMapExists_ReturnsStableMapContract()
        {
            StubInputMap gameplay = new StubInputMap("Gameplay");
            IInputService service = CreateService(gameplay);

            Assert.That(service.Maps, Is.EqualTo(new[] { gameplay }));
            Assert.That(service.ContainsMap("Gameplay"), Is.True);
            Assert.That(service.ContainsMap("Missing"), Is.False);
            Assert.That(service.TryGetMap("Gameplay", out IInputMap found), Is.True);
            Assert.That(found, Is.SameAs(gameplay));
            Assert.That(service.TryGetMap(" ", out found), Is.False);
            Assert.That(found, Is.Null);
            Assert.That(service.GetMap("Gameplay"), Is.SameAs(gameplay));
            Assert.That(
                () => service.GetMap("Missing"),
                Throws.InvalidOperationException.With.Message.Contains("Missing"));
        }

        [Test]
        public void Ownership_WhenNestedOwnersAndSuspensions_RestoresOnlyOwnedMaps()
        {
            StubInputMap gameplay = new StubInputMap("Gameplay");
            StubInputMap menu = new StubInputMap("Menu");
            IInputService service = CreateService(gameplay, menu);

            IInputMapHandle firstOwner = service.AcquireMap("Gameplay");
            IInputMapHandle secondOwner = service.AcquireMap("Gameplay");
            service.EnableMap("Menu");

            Assert.That(gameplay.IsEnabled, Is.True);
            Assert.That(menu.IsEnabled, Is.True);
            Assert.That(gameplay.EnableCount, Is.EqualTo(1));

            IInputSuspensionHandle firstSuspension = service.AcquireSuspension();
            IInputSuspensionHandle secondSuspension = service.AcquireSuspension();

            Assert.That(service.IsSuspended, Is.True);
            Assert.That(gameplay.IsEnabled, Is.False);
            Assert.That(menu.IsEnabled, Is.False);

            firstSuspension.Dispose();
            Assert.That(service.IsSuspended, Is.True);
            Assert.That(gameplay.IsEnabled, Is.False);

            secondSuspension.Dispose();
            Assert.That(service.IsSuspended, Is.False);
            Assert.That(gameplay.IsEnabled, Is.True);
            Assert.That(menu.IsEnabled, Is.True);

            firstOwner.Dispose();
            Assert.That(gameplay.IsEnabled, Is.True);
            secondOwner.Dispose();
            Assert.That(gameplay.IsEnabled, Is.False);

            service.DisableMap("Menu");
            Assert.That(menu.IsEnabled, Is.False);

            firstOwner.Dispose();
            secondSuspension.Dispose();
            Assert.That(firstOwner.IsActive, Is.False);
            Assert.That(secondSuspension.IsActive, Is.False);
        }

        [Test]
        public void AcquireSuspension_WhenDisableRunsSubscriber_MapStaysDisabledUntilResume()
        {
            StubInputMap gameplay = new StubInputMap("Gameplay");
            StubInputMap menu = new StubInputMap("Menu");
            IInputService service = CreateService(gameplay, menu);
            service.EnableMap("Gameplay");
            IInputMapHandle acquired = null;
            gameplay.Disabled = () => acquired = service.AcquireMap("Menu");

            IInputSuspensionHandle suspension = service.AcquireSuspension();

            Assert.That(service.IsSuspended, Is.True);
            Assert.That(menu.IsEnabled, Is.False);
            gameplay.Disabled = null;
            suspension.Dispose();
            Assert.That(menu.IsEnabled, Is.True);
            acquired.Dispose();
        }

        [Test]
        public void AcquireMap_WhenEnableFails_RollsBackOwnershipForRetry()
        {
            StubInputMap gameplay = new StubInputMap("Gameplay")
            {
                EnableException = new InvalidOperationException("enable failed")
            };
            IInputService service = CreateService(gameplay);

            Assert.That(
                () => service.AcquireMap("Gameplay"),
                Throws.TypeOf<InvalidOperationException>());

            gameplay.EnableException = null;
            IInputMapHandle owner = service.AcquireMap("Gameplay");
            owner.Dispose();

            Assert.That(gameplay.EnableCount, Is.EqualTo(2));
            Assert.That(gameplay.DisableCount, Is.EqualTo(1));
            Assert.That(gameplay.IsEnabled, Is.False);
        }

        [Test]
        public void DisableAll_WhenOneMapFails_AggregatesAndClearsAllOwners()
        {
            StubInputMap gameplay = new StubInputMap("Gameplay");
            StubInputMap menu = new StubInputMap("Menu");
            IInputService service = CreateService(gameplay, menu);
            IInputMapHandle gameplayOwner = service.AcquireMap("Gameplay");
            IInputMapHandle menuOwner = service.AcquireMap("Menu");
            gameplay.DisableException = new InvalidOperationException("disable failed");

            AggregateException caught = Assert.Throws<AggregateException>(
                () => service.DisableAll());

            Assert.That(caught.InnerExceptions, Has.Count.EqualTo(1));
            Assert.That(gameplayOwner.IsActive, Is.False);
            Assert.That(menuOwner.IsActive, Is.False);
            Assert.That(menu.IsEnabled, Is.False);

            gameplay.DisableException = null;
            service.DisableAll();
            Assert.That(gameplay.IsEnabled, Is.False);
        }

        [Test]
        public void Construction_WhenSourceIsInvalid_FailsBeforeServiceEscapes()
        {
            Assert.That(
                () => CreateService(new NullMapSource()),
                Throws.TypeOf<InvalidOperationException>());

            StubInputMap duplicate = new StubInputMap("Gameplay");
            Assert.That(
                () => CreateService(duplicate, duplicate),
                Throws.TypeOf<InvalidOperationException>());
        }

        private IInputService CreateService(params IInputMap[] maps)
        {
            return CreateService(new StubInputSource(maps));
        }

        private IInputService CreateService(IInputSource source)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<IInputSource>(source);
            builder.Modules.Add(new InputModule());
            _application = builder.Build();
            return _application.Services.GetRequiredService<IInputService>();
        }

        private sealed class StubInputSource : IInputSource
        {
            public StubInputSource(IReadOnlyList<IInputMap> maps)
            {
                Maps = maps;
            }

            public IReadOnlyList<IInputMap> Maps { get; }
        }

        private sealed class NullMapSource : IInputSource
        {
            public IReadOnlyList<IInputMap> Maps => null;
        }

        private sealed class StubInputMap : IInputMap
        {
            public StubInputMap(string id)
            {
                Id = id;
                Actions = Array.Empty<IInputAction>();
            }

            public string Id { get; }

            public bool IsEnabled { get; private set; }

            public IReadOnlyList<IInputAction> Actions { get; }

            public int EnableCount { get; private set; }

            public int DisableCount { get; private set; }

            public Exception EnableException { get; set; }

            public Exception DisableException { get; set; }

            public Action Disabled { get; set; }

            public void Enable()
            {
                EnableCount++;
                if (EnableException != null)
                {
                    throw EnableException;
                }

                IsEnabled = true;
            }

            public void Disable()
            {
                DisableCount++;
                if (DisableException != null)
                {
                    throw DisableException;
                }

                IsEnabled = false;
                Disabled?.Invoke();
            }

            public bool ContainsAction(string actionId) => false;

            public bool TryGetAction(string actionId, out IInputAction action)
            {
                action = null;
                return false;
            }

            public IInputAction GetAction(string actionId) =>
                throw new InvalidOperationException();

            public bool TryGetValueAction<TValue>(
                string actionId,
                out IInputValueAction<TValue> action)
            {
                action = null;
                return false;
            }

            public IInputValueAction<TValue> GetValueAction<TValue>(string actionId) =>
                throw new InvalidOperationException();
        }
    }
}
