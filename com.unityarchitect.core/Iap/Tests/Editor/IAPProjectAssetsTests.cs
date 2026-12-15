using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Platforms.Unity.IAP.Editor;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.IAP.Tests
{
    public sealed class IAPProjectAssetsTests
    {
        [Test]
        public void Rename_MovesSavedProductReferencesAndLeavesOtherText()
        {
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/IAPRenameHolder.asset");
            var holder = ScriptableObject.CreateInstance<IAPProductReferenceHolder>();
            holder.product = new IAPProductReference("rename_probe_product");
            holder.unrelated = "rename_probe_product";
            try
            {
                AssetDatabase.CreateAsset(holder, path);
                Assert.That(IAPProjectAssets.RenameProductReferences("rename_probe_product", "rename_probe_renamed"),
                    Is.EqualTo(1));
                Assert.That(holder.product.ProductId, Is.EqualTo("rename_probe_renamed"));
                Assert.That(holder.unrelated, Is.EqualTo("rename_probe_product"));
            }
            finally
            {
                AssetDatabase.DeleteAsset(path);
            }
        }

        [Test]
        public void PackageSamples_GiveWayToTheProjectsOwnAsset()
        {
            var sample = ScriptableObject.CreateInstance<IAPCatalog>();
            var own = ScriptableObject.CreateInstance<IAPCatalog>();
            try
            {
                var both = new List<IAPCatalog> { sample, own };
                IAPProjectAssets.DropPackageSamples(both, asset => asset == sample);
                Assert.That(both, Is.EqualTo(new[] { own }));

                var samplesOnly = new List<IAPCatalog> { sample };
                IAPProjectAssets.DropPackageSamples(samplesOnly, asset => asset == sample);
                Assert.That(samplesOnly, Is.EqualTo(new[] { sample }), "a project without its own keeps the samples");
            }
            finally
            {
                Object.DestroyImmediate(sample);
                Object.DestroyImmediate(own);
            }
        }
    }
}
