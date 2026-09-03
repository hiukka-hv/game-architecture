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
                if (options.Query)
                {
                    Console.WriteLine(
                        PublicApiSnapshotQuery.Execute(
                            options.ProjectRoot,
                            options.OutputPath,
                            options.EvidenceOutputPath,
                            options.QueryRequest));
                    return 0;
                }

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
                bool check,
                bool query,
                PublicApiSnapshotQuery.Request queryRequest)
            {
                ProjectRoot = projectRoot;
                ScopePath = scopePath;
                OutputPath = outputPath;
                EvidenceOutputPath = evidenceOutputPath;
                EvidenceOnly = evidenceOnly;
                Check = check;
                Query = query;
                QueryRequest = queryRequest;
            }

            public string ProjectRoot { get; }

            public string ScopePath { get; }

            public string OutputPath { get; }

            public string EvidenceOutputPath { get; }

            public bool EvidenceOnly { get; }

            public bool Check { get; }

            public bool Query { get; }

            public PublicApiSnapshotQuery.Request QueryRequest { get; }

            public static Options Parse(IReadOnlyList<string> args)
            {
                string projectRoot = Directory.GetCurrentDirectory();
                string scopePath = "Tools/UnityArchitect.PublicApi/PublicApiInventoryScope.json";
                string outputPath = ".agents/knowledge/foundation-public-api-inventory.json";
                string evidenceOutputPath =
                    ".agents/knowledge/foundation-public-api-evidence-candidates.json";
                bool evidenceOnly = false;
                bool check = false;
                bool query = false;
                string? queryId = null;
                string? queryOwner = null;
                string? queryAssembly = null;
                string? queryType = null;
                string? queryMember = null;
                string? queryReadiness = null;
                int queryLimit = PublicApiSnapshotQuery.DefaultLimit;
                bool hasQueryLimit = false;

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
                        case "--query":
                            query = true;
                            break;
                        case "--id":
                            queryId = ReadValue(args, ref index, argument);
                            break;
                        case "--owner":
                            queryOwner = ReadValue(args, ref index, argument);
                            break;
                        case "--assembly":
                            queryAssembly = ReadValue(args, ref index, argument);
                            break;
                        case "--type":
                            queryType = ReadValue(args, ref index, argument);
                            break;
                        case "--member":
                            queryMember = ReadValue(args, ref index, argument);
                            break;
                        case "--readiness":
                            queryReadiness = ReadValue(args, ref index, argument);
                            break;
                        case "--limit":
                            string limitValue = ReadValue(args, ref index, argument);
                            if (!int.TryParse(limitValue, out queryLimit) ||
                                queryLimit < 1 ||
                                queryLimit > PublicApiSnapshotQuery.MaximumLimit)
                            {
                                throw new ArgumentException(
                                    $"--limit must be between 1 and " +
                                    $"{PublicApiSnapshotQuery.MaximumLimit}.");
                            }

                            hasQueryLimit = true;
                            break;
                        case "--help":
                        case "-h":
                            throw new ArgumentException(
                                "Usage: dotnet run --project Tools/UnityArchitect.PublicApi -- " +
                                "[--project-root PATH] [--scope PATH] [--output PATH] " +
                                "[--evidence-output PATH] [--evidence-only] [--check] " +
                                "[--query (--id ID | --owner OWNER | --assembly ASSEMBLY | " +
                                "--type TYPE | --member TEXT | --readiness STATE) " +
                                "[--limit COUNT]]");
                        default:
                            throw new ArgumentException($"Unknown argument '{argument}'.");
                    }
                }

                PublicApiSnapshotQuery.Request queryRequest =
                    new PublicApiSnapshotQuery.Request(
                        queryId,
                        queryOwner,
                        queryAssembly,
                        queryType,
                        queryMember,
                        queryReadiness,
                        queryLimit);
                if (query && (evidenceOnly || check))
                {
                    throw new ArgumentException(
                        "--query cannot be combined with --evidence-only or --check.");
                }

                if (query && !queryRequest.HasSelector)
                {
                    throw new ArgumentException("--query requires at least one selector.");
                }

                if (!query && (queryRequest.HasSelector || hasQueryLimit))
                {
                    throw new ArgumentException(
                        "Query selectors and --limit require --query.");
                }

                return new Options(
                    projectRoot,
                    scopePath,
                    outputPath,
                    evidenceOutputPath,
                    evidenceOnly,
                    check,
                    query,
                    queryRequest);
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
