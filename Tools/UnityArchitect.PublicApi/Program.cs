using System;
using System.Collections.Generic;
using System.IO;

namespace UnityArchitect.Tools.PublicApi
{
    internal static class Program
    {
        private const int InputErrorExitCode = 2;
        private const int StaleSnapshotExitCode = 3;

        public static int Main(string[] args)
        {
            try
            {
                Options options = Options.Parse(args);
                PublicApiInventory.ExecutionResult result = PublicApiInventory.Execute(
                    options.ProjectRoot,
                    options.ScopePath,
                    options.OutputPath,
                    options.Check || options.EvidenceOnly);

                Console.WriteLine(result.Summary);
                if (!result.IsCurrent)
                {
                    return StaleSnapshotExitCode;
                }

                ApiEvidenceCandidateMap.ExecutionResult evidenceResult =
                    ApiEvidenceCandidateMap.Execute(
                        options.ProjectRoot,
                        options.ScopePath,
                    options.OutputPath,
                    options.EvidenceOutputPath,
                    options.Check);
                Console.WriteLine(evidenceResult.Summary);
                return evidenceResult.IsCurrent ? 0 : StaleSnapshotExitCode;
            }
            catch (ArgumentException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return InputErrorExitCode;
            }
            catch (InvalidDataException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return InputErrorExitCode;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private sealed class Options
        {
            private Options(
                string projectRoot,
                string scopePath,
                string outputPath,
                string evidenceOutputPath,
                bool evidenceOnly,
                bool check)
            {
                ProjectRoot = projectRoot;
                ScopePath = scopePath;
                OutputPath = outputPath;
                EvidenceOutputPath = evidenceOutputPath;
                EvidenceOnly = evidenceOnly;
                Check = check;
            }

            public string ProjectRoot { get; }

            public string ScopePath { get; }

            public string OutputPath { get; }

            public string EvidenceOutputPath { get; }

            public bool EvidenceOnly { get; }

            public bool Check { get; }

            public static Options Parse(IReadOnlyList<string> args)
            {
                string projectRoot = Directory.GetCurrentDirectory();
                string scopePath = "Tools/UnityArchitect.PublicApi/PublicApiInventoryScope.json";
                string outputPath = ".agents/knowledge/foundation-public-api-inventory.json";
                string evidenceOutputPath =
                    ".agents/knowledge/foundation-public-api-evidence-candidates.json";
                bool evidenceOnly = false;
                bool check = false;

                for (int index = 0; index < args.Count; index++)
                {
                    string argument = args[index];
                    switch (argument)
                    {
                        case "--project-root":
                            projectRoot = ReadValue(args, ref index, argument);
                            break;
                        case "--scope":
                            scopePath = ReadValue(args, ref index, argument);
                            break;
                        case "--output":
                            outputPath = ReadValue(args, ref index, argument);
                            break;
                        case "--evidence-output":
                            evidenceOutputPath = ReadValue(args, ref index, argument);
                            break;
                        case "--evidence-only":
                            evidenceOnly = true;
                            break;
                        case "--check":
                            check = true;
                            break;
                        case "--help":
                        case "-h":
                            throw new ArgumentException(
                                "Usage: dotnet run --project Tools/UnityArchitect.PublicApi -- " +
                                "[--project-root PATH] [--scope PATH] [--output PATH] " +
                                "[--evidence-output PATH] [--evidence-only] [--check]");
                        default:
                            throw new ArgumentException($"Unknown argument '{argument}'.");
                    }
                }

                return new Options(
                    projectRoot,
                    scopePath,
                    outputPath,
                    evidenceOutputPath,
                    evidenceOnly,
                    check);
            }

            private static string ReadValue(
                IReadOnlyList<string> args,
                ref int index,
                string argument)
            {
                index++;
                if (index >= args.Count || string.IsNullOrWhiteSpace(args[index]))
                {
                    throw new ArgumentException($"{argument} requires a value.");
                }

                return args[index];
            }
        }
    }
}
