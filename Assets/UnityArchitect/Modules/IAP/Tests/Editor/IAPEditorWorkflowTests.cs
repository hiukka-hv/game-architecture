using NUnit.Framework;
using UnityArchitect.Platforms.Unity.IAP.Editor;

namespace UnityArchitect.IAP.Tests
{
    public sealed class IAPEditorWorkflowTests
    {
        [Test]
        public void ProcessorTemplate_IsEditableAndFailClosed()
        {
            string source = IAPImplementationAssetCreator
                .CreateProcessorTemplate("GamePurchaseProcessor");

            StringAssert.Contains(
                "class GamePurchaseProcessor : " +
                "UnityIAPPurchaseProcessorAsset",
                source);
            StringAssert.Contains(
                "IAPPurchaseProcessingResult.Deferred(",
                source);
            StringAssert.DoesNotContain(
                "IAPPurchaseProcessingResult.Fulfilled(",
                source);
        }

        [Test]
        public void VerificationTemplate_IsEditableAndFailClosed()
        {
            string source = IAPImplementationAssetCreator
                .CreateVerificationTemplate("GameReceiptVerifier");

            StringAssert.Contains(
                "class GameReceiptVerifier : " +
                "UnityIAPServerVerificationAsset",
                source);
            StringAssert.Contains(
                "IAPPurchaseVerificationResult.Deferred(",
                source);
            StringAssert.DoesNotContain(
                "IAPPurchaseVerificationResult.Verified(",
                source);
        }

        [TestCase("Player Purchase Processor", "PlayerPurchaseProcessor")]
        [TestCase("123 Processor", "_123Processor")]
        [TestCase("", "IAPImplementation")]
        public void GeneratedClassName_IsValidIdentifier(
            string input,
            string expected)
        {
            Assert.That(
                IAPImplementationAssetCreator.MakeValidClassName(input),
                Is.EqualTo(expected));
        }
    }
}
