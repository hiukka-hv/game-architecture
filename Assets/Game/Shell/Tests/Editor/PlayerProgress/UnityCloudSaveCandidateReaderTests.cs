using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.Threading;
using UnityEngine.TestTools;
using Reader = UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveCandidateReader;
using Transport = UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveHttpTransport;
using Game.Tests;

namespace Game.PlayerProgress.Tests
{
    public sealed class UnityCloudSaveCandidateReaderTests
    {
        private const string FirstKey = Reader.CandidatePrefix + "00000000000000000000000000000001";
        private const string SecondKey = Reader.CandidatePrefix + "00000000000000000000000000000002";
        private static readonly Reader.Session CapturedSession = new Reader.Session(
            "project", "environment", "player", "synthetic-token", 7);

        [TestCase(false)]
        [TestCase(true)]
        public async Task ReadAsync_WhenRequestsConsumeTime_UsesOneTotalDeadline(bool expires)
        {
            FakeTransport transport = new FakeTransport(Page(Metadata(FirstKey)),
                Page(Item(FirstKey, "\"payload\"")), Page(Metadata(FirstKey)))
            {
                ResponseDelay = TimeSpan.FromMilliseconds(expires ? 600 : 30)
            };
            Reader.Observation result = await new Reader(transport, new UnityCloudSaveCapacityOptions(),
                new UnityCloudSaveTimingOptions(1, 30, 10)).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(expires ? Reader.Status.Timeout : Reader.Status.ObservedCandidates));
            Assert.That(transport.Timeouts.Count, Is.EqualTo(expires ? 2 : 3));
            Assert.That(transport.Timeouts[0], Is.LessThanOrEqualTo(TimeSpan.FromSeconds(1)));
            for (int index = 1; index < transport.Timeouts.Count; index++)
            {
                Assert.That(transport.Timeouts[index], Is.LessThan(transport.Timeouts[index - 1]));
            }
            if (expires)
            {
                Assert.That(result.Candidates, Is.Empty);
            }
        }

        [Test]
        public async Task ReadAsync_WhenConfiguredPayloadExceedsLegacyResponse_RetainsCompleteCandidate()
        {
            string payload = new string('x', 512 * 1024);
            FakeTransport transport = new FakeTransport(Page(Metadata(FirstKey)),
                Page(Item(FirstKey, "\"" + payload + "\"")), Page(Metadata(FirstKey)));
            Reader.Observation result = await new Reader(transport,
                new UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveCapacityOptions())
                .ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.ObservedCandidates));
            Assert.That(result.Candidates[0].Payload, Is.EqualTo(payload));
        }

        [Test]
        public async Task ReadAsync_WhenAggregateBudgetExceeded_ReturnsNoPartialCandidates()
        {
            string metadata = Metadata(FirstKey) + "," + Metadata(SecondKey);
            FakeTransport transport = new FakeTransport(Page(metadata),
                Page(Item(FirstKey, "\"" + new string('x', 600) + "\"")),
                Page(Item(SecondKey, "\"" + new string('x', 600) + "\"")));
            Reader.Observation result = await new Reader(transport,
                new UnityArchitect.Platforms.Unity.PlayerProgress.UnityCloudSaveCapacityOptions(
                    1000, 1000, 2000, 2000, 1000)).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.LimitExceeded));
            Assert.That(result.Candidates, Is.Empty);
        }

        [Test]
        public async Task ReadAsync_WhenPagesContainOtherData_LoadsOnlyCapturedCandidateKeys()
        {
            FakeTransport transport = new FakeTransport(
                Page(Metadata("other"), true),
                Page(Metadata(FirstKey) + "," + Metadata(SecondKey)),
                Page(Item(FirstKey, "\"first\"")),
                Page(Item(SecondKey, "\"second\"")),
                Page(Metadata("other"), true),
                Page(Metadata(FirstKey) + "," + Metadata(SecondKey)));
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.ObservedCandidates));
            Assert.That(result.Candidates.Count, Is.EqualTo(2));
            Assert.That(result.Candidates[0].Payload, Is.EqualTo("first"));
            Assert.That(transport.Uris[1].Query, Is.EqualTo("?after=other"));
            Assert.That(transport.Uris[2].Query, Is.EqualTo("?keys=" + FirstKey));
            Assert.That(transport.Uris[3].Query, Is.EqualTo("?keys=" + SecondKey));
            Assert.That(transport.Uris.TrueForAll(uri => uri.Host == Transport.ServiceHost &&
                uri.AbsolutePath.StartsWith("/v1/data/projects/project/players/player/", StringComparison.Ordinal)),
                Is.True);
        }

        [Test]
        public async Task ReadAsync_WhenCompleteListHasNoCandidates_ReportsOnlyObservedEmpty()
        {
            FakeTransport transport = new FakeTransport(Page(Metadata("settings")), Page(Metadata("settings")));
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.ObservedEmpty));
            Assert.That(transport.Uris.Count, Is.EqualTo(2));
        }

        [TestCase("{\"results\":[],\"links\":{\"next\":\"next\"}}")]
        [TestCase("{\"results\":[]}")]
        [TestCase("{\"results\":[],\"links\":{\"next\":false}}")]
        [TestCase("{\"results\":[],\"results\":[],\"links\":{}}")]
        [TestCase("{\"results\":[],\"links\":{}} {}")]
        [TestCase("{\"results\":[],/* secret */\"links\":{}}")]
        [TestCase("secret-invalid-json")]
        public async Task ReadAsync_WhenMalformedOrUnstableResponse_NeverReportsEmpty(string body)
        {
            Reader.Observation result = await new Reader(new FakeTransport(body))
                    .ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.InvalidResponse));
            Assert.That(result.Candidates, Is.Empty);
        }

        [Test]
        public async Task ReadAsync_WhenPageRepeats_StopsWithoutPartialCandidates()
        {
            FakeTransport transport = new FakeTransport(Page(Metadata(FirstKey), true), Page(Metadata(FirstKey), true));
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.Incomplete));
            Assert.That(result.Candidates, Is.Empty);
            Assert.That(transport.Uris.Count, Is.EqualTo(2));
        }

        [Test]
        public async Task ReadAsync_WhenLaterPageFails_DiscardsEarlierDiscovery()
        {
            FakeTransport transport = new FakeTransport(Page(Metadata(FirstKey), true));
            transport.FailureAfterResponses = Transport.Error.Http;
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.Incomplete));
            Assert.That(result.Candidates, Is.Empty);
        }

        [TestCase("missing")]
        [TestCase("changed-lock")]
        [TestCase("wrong-key")]
        [TestCase("more-items")]
        public async Task ReadAsync_WhenItemSetChanges_ReturnsIncomplete(string scenario)
        {
            string items = scenario == "missing" ? "" :
                Item(scenario == "wrong-key" ? SecondKey : FirstKey, "\"payload\"",
                    scenario == "changed-lock" ? "new-lock" : "lock");
            if (scenario == "more-items")
            {
                items += "," + Item(SecondKey, "\"extra\"");
            }
            Reader.Observation result = await new Reader(new FakeTransport(Page(Metadata(FirstKey)), Page(items)))
                .ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.Incomplete));
            Assert.That(result.Candidates, Is.Empty);
        }

        [TestCase(16, (int)Reader.Status.ObservedCandidates)]
        [TestCase(17, (int)Reader.Status.LimitExceeded)]
        public async Task ReadAsync_WhenCandidateBudgetReached_AdmitsOnlyCompleteSet(int count, int expected)
        {
            List<string> metadata = new List<string>();
            List<string> responses = new List<string>();
            for (int index = 0; index < count; index++)
            {
                string key = Reader.CandidatePrefix + index.ToString("x32");
                metadata.Add(Metadata(key));
                responses.Add(Page(Item(key, "\"payload\"")));
            }
            responses.Insert(0, Page(string.Join(",", metadata)));
            responses.Add(Page(string.Join(",", metadata)));
            FakeTransport transport = new FakeTransport(responses.ToArray());
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo((Reader.Status)expected));
            Assert.That(transport.Uris.Count, Is.EqualTo(count == 16 ? 18 : 1));
        }

        [TestCase(Reader.MaximumCandidateBytes, (int)Reader.Status.ObservedCandidates)]
        [TestCase(Reader.MaximumCandidateBytes + 1, (int)Reader.Status.LimitExceeded)]
        public async Task ReadAsync_WhenCandidateByteBudgetReached_UsesEncodedUtf8Size(int size, int expected)
        {
            string value = "\"" + new string('x', size - 2) + "\"";
            Reader.Observation result = await new Reader(new FakeTransport(
                Page(Metadata(FirstKey)), Page(Item(FirstKey, value)), Page(Metadata(FirstKey)))).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo((Reader.Status)expected));
        }

        [Test]
        public async Task ReadAsync_WhenPageBudgetExhausted_DoesNotRequestAnotherPage()
        {
            List<string> pages = new List<string>();
            for (int index = 0; index < 32; index++)
            {
                pages.Add(Page(Metadata("other" + index.ToString("D3")), true));
            }
            FakeTransport transport = new FakeTransport(pages.ToArray());
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.LimitExceeded));
            Assert.That(transport.Uris.Count, Is.EqualTo(32));
        }

        [Test]
        public async Task ReadAsync_WhenMetadataBudgetExhausted_CountsUnrelatedKeys()
        {
            List<string> pages = new List<string>();
            for (int page = 0; page < 21; page++)
            {
                List<string> keys = new List<string>();
                for (int index = 0; index < (page == 20 ? 48 : 100); index++)
                {
                    keys.Add(Metadata("other" + (page * 100 + index).ToString("D4")));
                }
                pages.Add(Page(string.Join(",", keys), true));
            }
            FakeTransport transport = new FakeTransport(pages.ToArray());
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.LimitExceeded));
            Assert.That(transport.Uris.Count, Is.EqualTo(21));
        }

        [Test]
        public async Task ReadAsync_WhenJsonExceedsParserBudgets_RejectsBeforeObservation()
        {
            string deep = new string('[', 20) + "0" + new string(']', 20);
            string many = string.Join(",", new string[9000]).Replace(",", "0,") + "0";
            foreach (string body in new[] { "{\"extra\":" + deep + ",\"results\":[],\"links\":{}}",
                "{\"extra\":[" + many + "],\"results\":[],\"links\":{}}" })
            {
                Reader.Observation result = await new Reader(new FakeTransport(body))
                    .ReadAsync(CapturedSession, () => 7);
                Assert.That(result.State, Is.EqualTo(Reader.Status.InvalidResponse));
            }
        }

        [Test]
        public async Task ReadAsync_WhenResponseExceedsByteCap_RejectsEvenUntrustedTransport()
        {
            Reader.Observation result = await new Reader(
                new FakeTransport(new string('x', Reader.MaximumResponseBytes + 1)))
                .ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.LimitExceeded));
        }

        [Test]
        public async Task ReadAsync_WhenSessionAlreadyChanged_DoesNotSendRequest()
        {
            FakeTransport transport = new FakeTransport(Page(""));
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 8);
            Assert.That(result.State, Is.EqualTo(Reader.Status.StaleSession));
            Assert.That(transport.Uris, Is.Empty);
        }

        [Test]
        public async Task ReadAsync_WhenSessionChangesDuringRequest_DiscardsLateResponse()
        {
            long generation = 7;
            FakeTransport transport = new FakeTransport(Page(Metadata(FirstKey), true));
            transport.OnRequest = () => generation = 8;
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => generation);
            Assert.That(result.State, Is.EqualTo(Reader.Status.StaleSession));
            Assert.That(result.Candidates, Is.Empty);
            Assert.That(transport.Uris.Count, Is.EqualTo(1));
        }

        [Test]
        public async Task ReadAsync_WhenCanceledDuringResponse_WaitsThenDiscardsPayload()
        {
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                TaskCompletionSource<Transport.Response> pending = new TaskCompletionSource<Transport.Response>();
                FakeTransport transport = new FakeTransport();
                transport.PendingResponse = pending.Task;
                Task<Reader.Observation> read = new Reader(transport)
                    .ReadAsync(CapturedSession, () => 7, cancellation.Token);
                cancellation.Cancel();
                Assert.That(read.IsCompleted, Is.False);
                pending.SetResult(Response(Page("")));
                Reader.Observation result = await read;
                Assert.That(result.State, Is.EqualTo(Reader.Status.Canceled));
            }
        }

        [TestCase((int)Transport.Error.Timeout, (int)Reader.Status.Timeout)]
        [TestCase((int)Transport.Error.TooLarge, (int)Reader.Status.LimitExceeded)]
        [TestCase((int)Transport.Error.Transport, (int)Reader.Status.Incomplete)]
        public async Task ReadAsync_WhenTransportFails_ReportsBoundedStatus(int error, int status)
        {
            FakeTransport transport = new FakeTransport();
            transport.FailureAfterResponses = (Transport.Error)error;
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo((Reader.Status)status));
            Assert.That(result.Candidates, Is.Empty);
        }

        [Test]
        public async Task ReadAsync_WhenAllSixteenPayloadsReachLimit_RetainsCompleteTwoMiBSet()
        {
            List<string> metadata = new List<string>();
            List<string> responses = new List<string>();
            string value = "\"" + new string('x', Reader.MaximumCandidateBytes - 2) + "\"";
            for (int index = 0; index < 16; index++)
            {
                string key = Reader.CandidatePrefix + index.ToString("x32");
                metadata.Add(Metadata(key));
                responses.Add(Page(Item(key, value)));
            }
            responses.Insert(0, Page(string.Join(",", metadata)));
            responses.Add(Page(string.Join(",", metadata)));
            Reader.Observation result = await new Reader(new FakeTransport(responses.ToArray()))
                .ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.ObservedCandidates));
            Assert.That(result.Candidates.Count, Is.EqualTo(16));
        }

        [Test]
        public async Task ReadAsync_WhenUtf8IsInvalid_RejectsWithoutReplacementCharacters()
        {
            FakeTransport transport = new FakeTransport();
            transport.PendingResponse = Task.FromResult(new Transport.Response(
                Transport.Error.None, 200, new byte[] { 0xff }));
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.InvalidResponse));
        }

        [Test]
        public async Task ReadAsync_WhenEnvelopeStringContainsEscapes_PreservesExactPayload()
        {
            string payload = "{\"amount\":9007199254740993,\"text\":\"Tiến trình\"}";
            string encoded = "\"{\\\"amount\\\":9007199254740993," +
                "\\\"text\\\":\\\"Tiến trình\\\"}\"";
            Reader.Observation result = await new Reader(new FakeTransport(
                Page(Metadata(FirstKey)), Page(Item(FirstKey, encoded)), Page(Metadata(FirstKey))))
                .ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.ObservedCandidates));
            Assert.That(result.Candidates[0].Payload, Is.EqualTo(payload));
        }

        [TestCase("added")]
        [TestCase("deleted")]
        [TestCase("changed-lock")]
        public async Task ReadAsync_WhenFinalMetadataChanged_DiscardsLoadedPayloads(string scenario)
        {
            string finalEntries = scenario == "deleted" ? "" : scenario == "added" ?
                Metadata(FirstKey) + "," + Metadata(SecondKey) :
                Metadata(FirstKey).Replace("lock", "changed");
            FakeTransport transport = new FakeTransport(
                Page(Metadata(FirstKey)), Page(Item(FirstKey, "\"payload\"")), Page(finalEntries));
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.Incomplete));
            Assert.That(result.Candidates, Is.Empty);
            Assert.That(transport.Uris.Count, Is.EqualTo(3));
        }

        [Test]
        public async Task ReadAsync_WhenCandidateAppearsAfterEmptyList_DoesNotReportEmpty()
        {
            FakeTransport transport = new FakeTransport(Page(""), Page(Metadata(FirstKey)));
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.Incomplete));
            Assert.That(result.Candidates, Is.Empty);
            Assert.That(transport.Uris.Count, Is.EqualTo(2));
        }

        [Test]
        public async Task ReadAsync_WhenFinalTraversalFails_DiscardsEarlierPayloads()
        {
            FakeTransport transport = new FakeTransport(
                Page(Metadata(FirstKey)), Page(Item(FirstKey, "\"payload\"")),
                Page(Metadata("other"), true));
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.Incomplete));
            Assert.That(result.Candidates, Is.Empty);
            Assert.That(transport.Uris.Count, Is.EqualTo(4));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task ReadAsync_WhenFinalTraversalLosesOwnership_DiscardsEarlierPayloads(bool shouldCancel)
        {
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                long generation = 7;
                FakeTransport transport = new FakeTransport(
                    Page(Metadata(FirstKey)), Page(Item(FirstKey, "\"payload\"")), Page(Metadata(FirstKey)));
                transport.OnRequest = () =>
                {
                    if (transport.Uris.Count != 3)
                    {
                        return;
                    }
                    if (shouldCancel)
                    {
                        cancellation.Cancel();
                    }
                    else
                    {
                        generation++;
                    }
                };
                Reader.Observation result = await new Reader(transport)
                    .ReadAsync(CapturedSession, () => generation, cancellation.Token);
                Assert.That(result.State,
                    Is.EqualTo(shouldCancel ? Reader.Status.Canceled : Reader.Status.StaleSession));
                Assert.That(result.Candidates, Is.Empty);
            }
        }

        [TestCase(1024, (int)Reader.Status.ObservedEmpty)]
        [TestCase(1025, (int)Reader.Status.LimitExceeded)]
        public async Task ReadAsync_WhenMetadataIsRechecked_SharesTotalKeyBudget(int keyCount, int expected)
        {
            List<string> pages = new List<string>();
            for (int traversal = 0; traversal < 2; traversal++)
            {
                for (int offset = 0; offset < keyCount; offset += 100)
                {
                    List<string> entries = new List<string>();
                    for (int index = offset; index < Math.Min(offset + 100, keyCount); index++)
                    {
                        entries.Add(Metadata("other" + index.ToString("D4")));
                    }
                    pages.Add(Page(string.Join(",", entries), offset + 100 < keyCount));
                }
            }
            FakeTransport transport = new FakeTransport(pages.ToArray());
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo((Reader.Status)expected));
            Assert.That(transport.Uris.Count, Is.EqualTo(22));
        }

        [Test]
        public async Task ReadAsync_WhenFinalTraversalExceedsPageBudget_DoesNotResetAllowance()
        {
            List<string> pages = new List<string>
            {
                Page(Metadata(FirstKey)),
                Page(Item(FirstKey, "\"payload\""))
            };
            for (int index = 0; index < 32; index++)
            {
                pages.Add(Page(Metadata("other" + index.ToString("D3")), true));
            }
            FakeTransport transport = new FakeTransport(pages.ToArray());
            Reader.Observation result = await new Reader(transport).ReadAsync(CapturedSession, () => 7);
            Assert.That(result.State, Is.EqualTo(Reader.Status.LimitExceeded));
            Assert.That(result.Candidates, Is.Empty);
            Assert.That(transport.Uris.Count, Is.EqualTo(33));
        }

        [UnityTest]
        public IEnumerator GetAsync_WhenChunkedBodyHitsLimit_EnforcesBytesWithoutContentLength()
        {
            return RunNativeAsync(async dispatcher =>
            {
                foreach (int size in new[] { 1024, 1025 })
                {
                    using (LoopbackServer server = new LoopbackServer(Chunked(new string('x', size))))
                    {
                        Transport transport = new Transport(dispatcher, true);
                        Transport.Response result = await transport.GetAsync(
                            server.Uri, "synthetic-token", "environment",
                            1024, TimeSpan.FromSeconds(3), CancellationToken.None);
                        Assert.That(result.Failure,
                            Is.EqualTo(size == 1024 ? Transport.Error.None : Transport.Error.TooLarge));
                        Assert.That(result.Bytes.Length, Is.EqualTo(size == 1024 ? size : 0));
                        Assert.That(await server.Request, Does.Contain("Authorization: Bearer synthetic-token"));
                        await server.Completion;
                    }
                }
            });
        }

        [UnityTest]
        public IEnumerator GetAsync_WhenRedirectReceived_DoesNotForwardCredentials()
        {
            return RunNativeAsync(async dispatcher =>
            {
                using (LoopbackServer destination = new LoopbackServer(""))
                using (LoopbackServer server = new LoopbackServer("HTTP/1.1 302 Found\r\nLocation: " +
                    destination.Uri.AbsoluteUri + "\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"))
                {
                    Transport.Response result = await new Transport(dispatcher, true).GetAsync(
                        server.Uri, "synthetic-token", "environment", 1024,
                        TimeSpan.FromSeconds(3), CancellationToken.None);
                    Assert.That(result.Failure, Is.EqualTo(Transport.Error.Http));
                    Assert.That(destination.HasAcceptedConnection, Is.False);
                    Assert.That(result.Bytes, Is.Empty);
                    await server.Completion;
                }
            });
        }

        [UnityTest]
        public IEnumerator GetAsync_WhenCanceledOrTimedOut_AbortsAndReleasesConnection()
        {
            return RunNativeAsync(async dispatcher =>
            {
                foreach (bool shouldCancel in new[] { true, false })
                {
                    using (CancellationTokenSource cancellation = new CancellationTokenSource())
                    using (LoopbackServer server = new LoopbackServer(null))
                    {
                        Task<Transport.Response> request = new Transport(dispatcher, true).GetAsync(
                            server.Uri, "synthetic-token", "environment", 1024,
                            TimeSpan.FromMilliseconds(shouldCancel ? 3000 : 300), cancellation.Token);
                        await server.Request;
                        if (shouldCancel)
                        {
                            cancellation.Cancel();
                        }
                        Transport.Response result = await request;
                        Assert.That(result.Failure,
                            Is.EqualTo(shouldCancel ? Transport.Error.Canceled : Transport.Error.Timeout));
                        Assert.That(result.Bytes, Is.Empty);
                        Task completed = await Task.WhenAny(server.Completion, Task.Delay(2000));
                        Assert.That(completed, Is.SameAs(server.Completion), "Aborted native connection must close.");
                        await server.Completion;
                    }
                }
            });
        }

        [UnityTest]
        public IEnumerator GetAsync_WhenHttpErrorIncludesPrivateBody_ReturnsOnlyStatus()
        {
            return RunNativeAsync(async dispatcher =>
            {
                const string body = "synthetic-private-payload";
                using (LoopbackServer server = new LoopbackServer(
                    "HTTP/1.1 401 Unauthorized\r\nContent-Length: " + body.Length +
                    "\r\nConnection: close\r\n\r\n" + body))
                {
                    Transport.Response result = await new Transport(dispatcher, true).GetAsync(
                        server.Uri, "synthetic-token", "environment", 1024,
                        TimeSpan.FromSeconds(3), CancellationToken.None);
                    Assert.That(result.Failure, Is.EqualTo(Transport.Error.Http));
                    Assert.That(result.StatusCode, Is.EqualTo(401));
                    Assert.That(result.Bytes, Is.Empty);
                    await server.Completion;
                }
            });
        }

        [TestCase("https://untrusted.invalid/data")]
        [TestCase("http://cloud-save.services.api.unity.com/data")]
        [TestCase("https://synthetic@cloud-save.services.api.unity.com/data")]
        [TestCase("https://cloud-save.services.api.unity.com:444/data")]
        public async Task GetAsync_WhenOriginIsNotAllowed_RejectsBeforeDispatch(string address)
        {
            ArgumentException failure = await AsyncAssert.ThrowsAsync<ArgumentException>(async () =>
                await new Transport(new TestDispatcher()).GetAsync(
                    new Uri(address), "synthetic-token", "environment", 1024,
                    TimeSpan.FromSeconds(1), CancellationToken.None).ConfigureAwait(false));
            Assert.That(failure.Message, Does.Not.Contain("synthetic-token"));
            Assert.That(failure.Message, Does.Not.Contain(address));
        }

        [UnityTest]
        public IEnumerator GetAsync_WhenCanceledBeforeDispatch_DoesNotConnect()
        {
            return RunNativeAsync(async dispatcher =>
            {
                using (CancellationTokenSource cancellation = new CancellationTokenSource())
                using (LoopbackServer server = new LoopbackServer(""))
                {
                    cancellation.Cancel();
                    Transport.Response result = await new Transport(dispatcher, true).GetAsync(
                        server.Uri, "synthetic-token", "environment", 1024,
                        TimeSpan.FromSeconds(3), cancellation.Token);
                    Assert.That(result.Failure, Is.EqualTo(Transport.Error.Canceled));
                    Assert.That(server.HasAcceptedConnection, Is.False);
                }
            });
        }

        private static IEnumerator RunNativeAsync(Func<IMainThreadDispatcher, Task> operation)
        {
            TestDispatcher dispatcher = new TestDispatcher();
            Task task = operation(dispatcher);
            DateTime deadline = DateTime.UtcNow.AddSeconds(15);
            while (!task.IsCompleted && DateTime.UtcNow < deadline)
            {
                dispatcher.Drain();
                yield return null;
            }
            Assert.That(task.IsCompleted, Is.True, "Bounded native test timed out.");
            task.GetAwaiter().GetResult();
        }

        private static string Metadata(string key)
        {
            return "{\"key\":\"" + key + "\",\"writeLock\":\"lock\"}";
        }

        private static string Item(string key, string value, string writeLock = "lock")
        {
            return "{\"key\":\"" + key + "\",\"writeLock\":\"" + writeLock + "\",\"value\":" + value + "}";
        }

        private static string Page(string entries, bool hasNext = false)
        {
            return "{\"results\":[" + entries + "],\"links\":{\"next\":" +
                (hasNext ? "\"https://untrusted.invalid/never-follow\"" : "null") + "}}";
        }

        private static Transport.Response Response(string body)
        {
            return new Transport.Response(Transport.Error.None, 200, Encoding.UTF8.GetBytes(body));
        }

        private static string Chunked(string body)
        {
            return "HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\nConnection: close\r\n\r\n" +
                body.Length.ToString("x") + "\r\n" + body + "\r\n0\r\n\r\n";
        }

        private sealed class FakeTransport : ICloudSaveHttpTransport
        {
            private readonly Queue<string> _responses;

            internal FakeTransport(params string[] responses)
            {
                _responses = new Queue<string>(responses);
            }

            internal TimeSpan ResponseDelay { get; set; }
            internal List<TimeSpan> Timeouts { get; } = new List<TimeSpan>();
            internal List<Uri> Uris { get; } = new List<Uri>();
            internal Action OnRequest { get; set; }
            internal Task<Transport.Response> PendingResponse { get; set; }
            internal Transport.Error FailureAfterResponses { get; set; } = Transport.Error.Http;

            public async Task<Transport.Response> GetAsync(Uri uri, string accessToken, string environmentId,
                int maximumBytes, TimeSpan timeout, CancellationToken cancellationToken)
            {
                Assert.That(accessToken, Is.EqualTo("synthetic-token"));
                Assert.That(environmentId, Is.EqualTo("environment"));
                Uris.Add(uri);
                OnRequest?.Invoke();
                Timeouts.Add(timeout);
                if (ResponseDelay > TimeSpan.Zero)
                {
                    await Task.Delay(ResponseDelay, cancellationToken).ConfigureAwait(false);
                }
                return await (PendingResponse ?? Task.FromResult(_responses.Count == 0 ?
                    new Transport.Response(FailureAfterResponses) : Response(_responses.Dequeue()))).ConfigureAwait(false);
            }
        }

        private sealed class TestDispatcher : IMainThreadDispatcher
        {
            private readonly int _threadId = Thread.CurrentThread.ManagedThreadId;
            private readonly Queue<Action> _actions = new Queue<Action>();

            public bool IsMainThread => Thread.CurrentThread.ManagedThreadId == _threadId;

            public bool TryPost(Action action)
            {
                lock (_actions)
                {
                    _actions.Enqueue(action);
                }
                return true;
            }

            public void Post(Action action)
            {
                TryPost(action);
            }

            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                return InvokeAsync(() => { action(); return true; }, cancellationToken);
            }

            public Task<T> InvokeAsync<T>(
                Func<T> function,
                CancellationToken cancellationToken = default)
            {
                if (IsMainThread)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return Task.FromResult(function());
                }
                TaskCompletionSource<T> completion = new TaskCompletionSource<T>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                Post(() =>
                {
                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        completion.SetResult(function());
                    }
                    catch (Exception exception)
                    {
                        completion.SetException(exception);
                    }
                });
                return completion.Task;
            }

            internal void Drain()
            {
                Assert.That(IsMainThread, Is.True);
                while (true)
                {
                    Action action;
                    lock (_actions)
                    {
                        if (_actions.Count == 0)
                        {
                            return;
                        }
                        action = _actions.Dequeue();
                    }
                    action();
                }
            }
        }

        private sealed class LoopbackServer : IDisposable
        {
            private readonly TcpListener _listener;
            private readonly TaskCompletionSource<string> _request = new TaskCompletionSource<string>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            private TcpClient _client;
            private volatile bool _hasAcceptedConnection;
            private volatile bool _isDisposed;

            internal LoopbackServer(string response)
            {
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                Uri = new Uri("http://127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port + "/probe");
                Completion = ServeAsync(response);
            }

            internal Uri Uri { get; }
            internal Task<string> Request => _request.Task;
            internal Task Completion { get; }
            internal bool HasAcceptedConnection => _hasAcceptedConnection;

            public void Dispose()
            {
                _isDisposed = true;
                _client?.Dispose();
                _listener.Stop();
            }

            private async Task ServeAsync(string response)
            {
                try
                {
                    using (TcpClient client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false))
                    {
                        _client = client;
                        _hasAcceptedConnection = true;
                        using (NetworkStream stream = client.GetStream())
                        {
                            List<byte> header = new List<byte>();
                            byte[] single = new byte[1];
                            while (header.Count < 16384 &&
                                await stream.ReadAsync(single, 0, 1).ConfigureAwait(false) != 0)
                            {
                                header.Add(single[0]);
                                int count = header.Count;
                                if (count >= 4 && header[count - 4] == 13 && header[count - 3] == 10 &&
                                    header[count - 2] == 13 && header[count - 1] == 10)
                                {
                                    break;
                                }
                            }
                            _request.TrySetResult(Encoding.ASCII.GetString(header.ToArray()));
                            if (response != null)
                            {
                                byte[] bytes = Encoding.ASCII.GetBytes(response);
                                await stream.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
                            }
                            else
                            {
                                try
                                {
                                    await stream.ReadAsync(single, 0, 1).ConfigureAwait(false);
                                }
                                catch (IOException)
                                {
                                    // Some platforms close an aborted connection using TCP reset.
                                }
                            }
                        }
                    }
                }
                catch (Exception exception)
                {
                    if (!_isDisposed)
                    {
                        _request.TrySetException(exception);
                        throw;
                    }
                }
            }
        }
    }
}
