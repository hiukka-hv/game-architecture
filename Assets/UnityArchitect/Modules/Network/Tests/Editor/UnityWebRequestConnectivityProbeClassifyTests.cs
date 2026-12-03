using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Network;
using UnityEngine.Networking;

namespace UnityArchitect.Systems.Network.Tests
{
    public sealed class UnityWebRequestConnectivityProbeClassifyTests
    {
        [Test]
        public void Classify_SuccessWithExpectedCode_IsOnline()
        {
            ConnectivityProbeResult result = Classify(UnityWebRequest.Result.Success, 204L, null);

            Assert.That(result.Status, Is.EqualTo(ConnectivityProbeStatus.Online));
            Assert.That(result.ResponseCode, Is.EqualTo(204L));
        }

        [Test]
        public void Classify_SuccessWithOtherCode_IsUnexpectedResponse()
        {
            ConnectivityProbeResult result = Classify(UnityWebRequest.Result.Success, 200L, "captive portal");

            Assert.That(result.Status, Is.EqualTo(ConnectivityProbeStatus.UnexpectedResponse));
            Assert.That(result.Detail, Does.Contain("Expected HTTP 204 but received 200"));
        }

        [Test]
        public void Classify_ConnectionError_IsInternetUnreachable()
        {
            ConnectivityProbeResult result = Classify(UnityWebRequest.Result.ConnectionError, 0L, "no route");

            Assert.That(result.Status, Is.EqualTo(ConnectivityProbeStatus.InternetUnreachable));
            Assert.That(result.Detail, Is.EqualTo("no route"));
        }

        [TestCase(500L)]
        [TestCase(503L)]
        public void Classify_ProtocolErrorFromServer_IsServiceUnavailable(long code)
        {
            ConnectivityProbeResult result = Classify(UnityWebRequest.Result.ProtocolError, code, "server");

            Assert.That(result.Status, Is.EqualTo(ConnectivityProbeStatus.ServiceUnavailable));
            Assert.That(result.ResponseCode, Is.EqualTo(code));
        }

        [Test]
        public void Classify_ProtocolErrorFromClient_IsUnexpectedResponse()
        {
            ConnectivityProbeResult result = Classify(UnityWebRequest.Result.ProtocolError, 404L, "not found");

            Assert.That(result.Status, Is.EqualTo(ConnectivityProbeStatus.UnexpectedResponse));
        }

        [Test]
        public void Classify_DataProcessingError_IsFailed()
        {
            ConnectivityProbeResult result = Classify(UnityWebRequest.Result.DataProcessingError, 204L, "bad data");

            Assert.That(result.Status, Is.EqualTo(ConnectivityProbeStatus.Failed));
        }

        [Test]
        public void Classify_NegativeResponseCode_IsTreatedAsZero()
        {
            ConnectivityProbeResult result = Classify(UnityWebRequest.Result.ConnectionError, -1L, null);

            Assert.That(result.ResponseCode, Is.EqualTo(0L));
        }

        private static ConnectivityProbeResult Classify(UnityWebRequest.Result outcome, long code, string error)
        {
            return UnityWebRequestConnectivityProbe.Classify(outcome, code, error, 204L);
        }
    }
}
