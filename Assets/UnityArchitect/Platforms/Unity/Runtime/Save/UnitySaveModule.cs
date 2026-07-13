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

        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        private readonly string _directoryName;

        public IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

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

            services.AddSingleton<ISaveSerializer>(
                new UnityJsonSaveSerializer());

            services.AddSingleton<ISaveStorage>(
                new UnityFileSaveStorage(
                    directoryPath));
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