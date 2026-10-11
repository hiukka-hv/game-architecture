using Game.Server.PlayerProgress;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Server.Tests
{
    public sealed class PlayerProgressLookupServiceTests
    {
        private const string Key = "player_progress_candidate_v1_0123456789abcdef0123456789abcdef";

        [Test]
        public void PolicyKey_WhenUsedWithCloudSave_UsesSupportedCharacters()
        {
            Assert.That(PlayerProgressLookupPolicy.PolicyKey,
                Does.Match("^[A-Za-z0-9_-]{1,255}$"));
        }

        [Test]
        public async Task Lookup_WhenStable_ReturnsCompleteOpaqueSnapshotWithWireIdentity()
        {
            string payload = "{\"settings\":{\"language\":\"ja\"},\"gameplay\":{\"level\":47}}";
            List<string> requests = new List<string>();
            PlayerProgressLookupService service = Service((path, _) =>
            {
                requests.Add(path);
                return path.Contains("/protected/") ? Policy() :
                    path.Contains("/items?") ? Items(payload) : Keys();
            });
            PlayerProgressLookupResponse result = await service.LookupAsync("project", "sandbox", "qa", "source");
            Assert.That(result.Status, Is.EqualTo("Observed"));
            Assert.That(result.Entries.Single().Payload, Is.EqualTo(payload));
            Assert.That(requests.Count, Is.EqualTo(4));
            Assert.That(requests[0], Does.Contain("/players/qa/protected/"));
            Assert.That(requests.Skip(1).All(p => p.Contains("/players/source/")), Is.True);
            JObject wire = JObject.Parse(JsonConvert.SerializeObject(new { output = result }));
            Assert.That((int?)wire["output"]?["version"], Is.EqualTo(1));
            Assert.That((string?)wire["output"]?["playerId"], Is.EqualTo("source"));
            Assert.That((string?)wire["output"]?["entries"]?[0]?["payload"], Is.EqualTo(payload));
        }

        [TestCase("missing")]
        [TestCase("disabled")]
        [TestCase("environment")]
        [TestCase("limit")]
        [TestCase("type")]
        public async Task Lookup_WhenGrantInvalid_NeverReadsSource(string variant)
        {
            int requests = 0;
            PlayerProgressLookupService service = Service((_, _) =>
            {
                requests++;
                JObject policy = Policy();
                if (variant == "missing")
                {
                    policy["results"] = new JArray();
                }
                else if (variant == "disabled")
                {
                    policy["results"]![0]!["value"]!["enabled"] = false;
                }
                else if (variant == "environment")
                {
                    policy["results"]![0]!["value"]!["environmentId"] = "production";
                }
                else
                {
                    policy["results"]![0]!["value"]!["limits"]!["responseBytes"] =
                        variant == "limit" ? new JValue(int.MaxValue) : new JValue("100");
                }
                return policy;
            });
            PlayerProgressLookupResponse result = await service.LookupAsync("project", "sandbox", "qa", "source");
            Assert.That(result.Status, Is.EqualTo("Incomplete"));
            Assert.That(result.Entries, Is.Empty);
            Assert.That(requests, Is.EqualTo(1));
        }

        [TestCase("changed")]
        [TestCase("missing")]
        [TestCase("oversized")]
        [TestCase("transport")]
        public async Task Lookup_WhenObservationFails_ReturnsNoPartialEntries(string variant)
        {
            int discovery = 0;
            PlayerProgressLookupService service = Service((path, _) =>
            {
                if (path.Contains("/protected/"))
                {
                    return Policy();
                }
                if (path.Contains("/items?"))
                {
                    if (variant == "transport")
                    {
                        throw new InvalidOperationException("secret credential");
                    }
                    return variant == "missing" ? new JObject { ["results"] = new JArray() } :
                        Items(variant == "oversized" ? new string('x', 2049) : "snapshot");
                }
                discovery++;
                return Keys(variant == "changed" && discovery == 2 ? "new-lock" : "lock");
            });
            PlayerProgressLookupResponse result = await service.LookupAsync("project", "sandbox", "qa", "source");
            Assert.That(result.Status, Is.Not.EqualTo("Observed"));
            Assert.That(result.Entries, Is.Empty);
            Assert.That(JsonConvert.SerializeObject(result), Does.Not.Contain("secret"));
        }

        [Test]
        public async Task Lookup_WhenEmpty_ConfirmsBeforeReportingEmpty()
        {
            int requests = 0;
            PlayerProgressLookupService service = Service((path, _) =>
            {
                requests++;
                return path.Contains("/protected/") ? Policy() : new JObject { ["results"] = new JArray() };
            });
            PlayerProgressLookupResponse result = await service.LookupAsync("project", "sandbox", "qa", "source");
            Assert.That(result.Status, Is.EqualTo("Observed"));
            Assert.That(result.Entries, Is.Empty);
            Assert.That(requests, Is.EqualTo(3));
        }

        [Test]
        public async Task Lookup_WhenCanceled_DoesNotPublishCandidates()
        {
            using CancellationTokenSource cancellation = new CancellationTokenSource();
            PlayerProgressLookupService service = Service((path, _) =>
            {
                if (!path.Contains("/protected/"))
                {
                    cancellation.Cancel();
                }
                return path.Contains("/protected/") ? Policy() : Keys();
            });
            PlayerProgressLookupResponse result =
                await service.LookupAsync("project", "sandbox", "qa", "source", cancellation.Token);
            Assert.That(result.Status, Is.EqualTo("Canceled"));
            Assert.That(result.Entries, Is.Empty);
        }

        [Test]
        public async Task Lookup_WhenPaginationLinkIsUntrusted_UsesOnlyValidatedCursor()
        {
            List<string> paths = new List<string>();
            int page = 0;
            PlayerProgressLookupService service = Service((path, _) =>
            {
                paths.Add(path);
                if (path.Contains("/protected/"))
                {
                    return Policy();
                }
                if (path.Contains("/items?"))
                {
                    return Items("snapshot");
                }
                page++;
                return page % 2 == 1 ? new JObject
                {
                    ["results"] = new JArray(new JObject { ["key"] = "a", ["writeLock"] = "lock" }),
                    ["links"] = new JObject { ["next"] = "https://attacker.invalid/secret" }
                } : Keys();
            });
            PlayerProgressLookupResponse result = await service.LookupAsync("project", "sandbox", "qa", "source");
            Assert.That(result.Status, Is.EqualTo("Observed"));
            Assert.That(paths.Any(p => p.Contains("attacker")), Is.False);
            Assert.That(paths.Count(p => p.EndsWith("?after=a")), Is.EqualTo(2));
        }

        [Test]
        public async Task Lookup_WhenKeyOrderRepeats_FailsClosed()
        {
            PlayerProgressLookupService service = Service((path, _) => path.Contains("/protected/") ? Policy() :
                new JObject
                {
                    ["results"] = new JArray(new JObject { ["key"] = "a", ["writeLock"] = "lock" }),
                    ["links"] = new JObject { ["next"] = "more" }
                });
            PlayerProgressLookupResponse result = await service.LookupAsync("project", "sandbox", "qa", "source");
            Assert.That(result.Status, Is.EqualTo("Incomplete"));
            Assert.That(result.Entries, Is.Empty);
        }

        private static PlayerProgressLookupService Service(Func<string, CancellationToken, JObject> response)
            => new PlayerProgressLookupService((path, _, _, token) => Task.FromResult(response(path, token)));

        private static JObject Keys(string writeLock = "lock") => new JObject
        {
            ["results"] = new JArray(new JObject { ["key"] = Key, ["writeLock"] = writeLock })
        };

        private static JObject Items(string payload) => new JObject
        {
            ["results"] = new JArray(new JObject { ["key"] = Key, ["writeLock"] = "lock", ["value"] = payload })
        };

        private static JObject Policy() => JObject.Parse("""
            {"results":[{"key":"player_progress_qa_lookup","value":{
            "enabled":true,"projectId":"project","environmentId":"sandbox",
            "limits":{"pages":10,"keys":100,"candidates":16,"envelopeBytes":2048,
            "readBytes":100000,"responseBytes":10000,"timeoutMs":10000}}}]}
            """);
    }
}
