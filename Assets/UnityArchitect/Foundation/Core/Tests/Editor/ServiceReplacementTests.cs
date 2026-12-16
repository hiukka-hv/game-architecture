using System;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Core.Tests
{
    public sealed class ServiceReplacementTests
    {
        [Test]
        public void ReplaceSingleton_PutsTheNewServiceWhereTheOldOneWas()
        {
            var builder = new ApplicationBuilder();
            builder.Services.AddSingleton<IGreeting>(new Greeting("template"));
            builder.Services.ReplaceSingleton<IGreeting>(provider => new Greeting("game"));

            using (IApplication application = builder.Build())
            {
                Assert.That(application.Services.GetRequiredService<IGreeting>().Text, Is.EqualTo("game"));
            }
        }

        [Test]
        public void ReplaceSingleton_ByType_BuildsTheGamesImplementation()
        {
            var builder = new ApplicationBuilder();
            builder.Services.AddSingleton<IGreeting>(new Greeting("template"));
            builder.Services.ReplaceSingleton<IGreeting, GameGreeting>();

            using (IApplication application = builder.Build())
            {
                Assert.That(application.Services.GetRequiredService<IGreeting>(), Is.InstanceOf<GameGreeting>());
            }
        }

        [Test]
        public void ReplaceSingleton_OfAServiceNobodyRegistered_Throws()
        {
            var services = new ApplicationBuilder().Services;

            Assert.Throws<InvalidOperationException>(() => services.ReplaceSingleton<IGreeting>(new Greeting("game")));
        }

        [Test]
        public void ReplaceSingleton_Twice_Throws()
        {
            var services = new ApplicationBuilder().Services;
            services.AddSingleton<IGreeting>(new Greeting("template"));
            services.ReplaceSingleton<IGreeting>(new Greeting("one"));

            Assert.Throws<InvalidOperationException>(() => services.ReplaceSingleton<IGreeting>(new Greeting("two")));
        }

        [Test]
        public void ReplaceSingleton_OfACollection_Throws()
        {
            var services = new ApplicationBuilder().Services;
            services.AddSingletonToCollection<IGreeting>(new Greeting("template"));

            Assert.Throws<InvalidOperationException>(() => services.ReplaceSingleton<IGreeting>(new Greeting("game")));
        }

        private interface IGreeting
        {
            string Text { get; }
        }

        private sealed class Greeting : IGreeting
        {
            public Greeting(string text)
            {
                Text = text;
            }

            public string Text { get; }
        }

        private sealed class GameGreeting : IGreeting
        {
            public string Text => "game";
        }
    }
}
