using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Input;

namespace UnityArchitect.Platforms.Unity.Input.Tests
{
    [TestFixture]
    public sealed class UnityInputAdapterTests
    {
        private IApplication _application;
        private InputActionAsset _asset;

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            if (_asset != null)
            {
                UnityEngine.Object.DestroyImmediate(_asset);
            }

            _application = null;
            _asset = null;
        }

        [Test]
        public void Source_WhenComposed_ProvidesStableMapActionAndValueContracts()
        {
            _asset = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap gameplay = new InputActionMap("Gameplay");
            gameplay.AddAction("Move", InputActionType.Value);
            gameplay.AddAction("Pause", InputActionType.Button);
            _asset.AddActionMap(gameplay);

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new InputModule());
            builder.Modules.Add(new UnityInputModule(_asset));
            _application = builder.Build();

            IInputSource source =
                _application.Services.GetRequiredService<IInputSource>();
            IInputService service =
                _application.Services.GetRequiredService<IInputService>();
            IInputMap map = source.Maps[0];

            Assert.That(service.Maps[0], Is.SameAs(map));
            Assert.That(map.Id, Is.EqualTo("Gameplay"));
            Assert.That(map.ContainsAction("Move"), Is.True);
            Assert.That(map.ContainsAction("Missing"), Is.False);
            Assert.That(map.TryGetAction("Pause", out IInputAction pause), Is.True);
            Assert.That(pause.Id, Is.EqualTo("Pause"));
            Assert.That(
                map.TryGetAction("Missing", out IInputAction missing),
                Is.False);
            Assert.That(missing, Is.Null);

            IInputValueAction<Vector2> first = map.GetValueAction<Vector2>("Move");
            Assert.That(
                map.TryGetValueAction("Move", out IInputValueAction<Vector2> second),
                Is.True);
            Assert.That(second, Is.SameAs(first));
            Assert.That(
                () => map.GetValueAction<float>("Move"),
                Throws.InvalidOperationException.With.Message.Contains("Vector2"));

            int valueChangeCount = 0;
            Action<Vector2> valueChanged = value => valueChangeCount++;
            first.ValueChanged += valueChanged;
            first.ValueChanged -= valueChanged;

            int startedCount = 0;
            Action started = () => startedCount++;
            pause.Started += started;
            pause.Started -= started;

            service.EnableMap("Gameplay");
            Assert.That(map.IsEnabled, Is.True);
            Assert.That(pause.IsEnabled, Is.True);
            Assert.That(valueChangeCount, Is.Zero);
            Assert.That(startedCount, Is.Zero);
            service.DisableAll();
            Assert.That(map.IsEnabled, Is.False);
        }

        [Test]
        public void Module_WhenArgumentsAreInvalid_FailsWithActionableContract()
        {
            Assert.That(
                () => new UnityInputModule(null),
                Throws.ArgumentNullException);

            _asset = ScriptableObject.CreateInstance<InputActionAsset>();
            UnityInputModule module = new UnityInputModule(_asset);

            Assert.That(module.Dependencies, Does.Contain(typeof(InputModule)));
            Assert.That(
                () => module.ConfigureServices(null),
                Throws.ArgumentNullException);
        }
    }
}
