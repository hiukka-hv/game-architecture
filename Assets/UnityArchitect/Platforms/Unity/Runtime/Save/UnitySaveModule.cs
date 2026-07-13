using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save
{
    public sealed class UnitySaveModule : IModule
    {
        private const string DefaultDirectoryName = "Saves";

        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(SaveModule)
            };

        private readonly string _directoryName;

        public IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        public UnitySaveModule(
            string directoryName = DefaultDirectoryName)
        {
            ValidateDirectoryName(directoryName);

            _directoryName = directoryName;
        }

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            string directoryPath =
                Path.Combine(
                    Application.persistentDataPath,
                    _directoryName);

            services.AddSingleton<UnityJsonSaveSerializer>(
                serviceProvider =>
                    new UnityJsonSaveSerializer());

            services.AddSingleton<ISaveSerializer>(
                serviceProvider =>
                    serviceProvider
                        .GetRequiredService<UnityJsonSaveSerializer>());

            services.AddSingleton<UnityFileSaveStorage>(
                serviceProvider =>
                    new UnityFileSaveStorage(
                        directoryPath));

            services.AddSingleton<ISaveStorage>(
                serviceProvider =>
                    serviceProvider
                        .GetRequiredService<UnityFileSaveStorage>());
        }

        private static void ValidateDirectoryName(
            string directoryName)
        {
            if (string.IsNullOrWhiteSpace(directoryName))
            {
                throw new ArgumentException(
                    "Save directory name cannot be null or whitespace.",
                    nameof(directoryName));
            }

            foreach (char character in directoryName)
            {
                bool isValid =
                    char.IsLetterOrDigit(character) ||
                    character == '-' ||
                    character == '_';

                if (!isValid)
                {
                    throw new ArgumentException(
                        "Save directory name may only contain letters, " +
                        "numbers, hyphens and underscores.",
                        nameof(directoryName));
                }
            }
        }
    }
}
