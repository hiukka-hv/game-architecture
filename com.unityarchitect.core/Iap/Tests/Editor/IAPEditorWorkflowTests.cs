using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Platforms.Unity.IAP.Editor;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.IAP.Tests
{
    public sealed class IAPEditorWorkflowTests
    {
        private const string SimulationAssetFolder =
            "Assets/UnityArchitect/Modules/IAP/Editor/Simulation/";

        [TestCase("Assets/UnityArchitect/Modules/IAP/Editor/Simulation/")]
        [TestCase("Packages/com.unityarchitect.core/Iap/Editor/Simulation/")]
        public void PurchaseSimulator_FindsItsAssetsWhateverTheModuleFolderCase(string folder)
        {
            Assert.That(IAPEditorPurchasePresenter.IsSimulatorAsset(folder + "IAPPurchaseSimulation.prefab",
                IAPEditorPurchasePresenter.PrefabPathSuffix), Is.True);
            Assert.That(IAPEditorPurchasePresenter.IsSimulatorAsset(folder + "IAPPurchaseSimulation.uxml",
                IAPEditorPurchasePresenter.TemplatePathSuffix), Is.True);
            Assert.That(IAPEditorPurchasePresenter.IsSimulatorAsset(folder + "Other.prefab",
                IAPEditorPurchasePresenter.PrefabPathSuffix), Is.False);
        }

        [Test]
        public void ProductSelection_WhenReorderedOrFiltered_KeepsIdentityAndReusesSnapshot()
        {
            WithProductList((catalog, list) =>
            {
                list.SelectProduct(1);
                int version = list.SnapshotVersion;
                SetProductListField(list, "_search", "no matching products");
                list.Synchronize();
                Assert.That(list.SelectedIndex, Is.EqualTo(1));
                Assert.That(list.SnapshotVersion, Is.EqualTo(version));
                using (SerializedObject serialized = new SerializedObject(catalog))
                {
                    serialized.FindProperty("entries").MoveArrayElement(1, 0);
                    serialized.ApplyModifiedProperties();
                }

                list.Synchronize();
                Assert.That(list.SelectedIndex, Is.Zero);
                Assert.That(catalog.Entries[list.SelectedIndex].Id, Is.EqualTo("second"));
            });
        }

        [Test]
        public void ProductSelection_WhenLocallyRenamed_KeepsRowAndUndoNeverSelectsNeighbor()
        {
            WithProductList((catalog, list) =>
            {
                list.SelectProduct(1);
                Undo.IncrementCurrentGroup();
                list.BeginRename();
                Assert.That(list.CommitRename("renamed"), Is.True);
                Undo.FlushUndoRecordObjects();
                list.InvalidateSnapshot();
                list.Synchronize();
                Assert.That(list.SelectedIndex, Is.EqualTo(1));
                Assert.That(catalog.Entries[1].Id, Is.EqualTo("renamed"));
                Undo.PerformUndo();
                list.InvalidateSnapshot();
                list.Synchronize();
                Assert.That(catalog.Entries[1].Id, Is.EqualTo("second"));
                Assert.That(list.SelectedIndex, Is.EqualTo(-1),
                    "An externally restored ID requires explicit reselection.");
            });
        }

        [Test]
        public void ProductRename_WhenCanceledInvalidOrStale_DoesNotChangeIdentity()
        {
            WithProductList((catalog, list) =>
            {
                list.SelectProduct(0);
                list.BeginRename();
                Assert.That(list.CommitRename("second"), Is.False);
                Assert.That(list.CommitRename("invalid id"), Is.False);
                Assert.That(list.CommitRename(""), Is.False);
                Assert.That(catalog.Entries[0].Id, Is.EqualTo("first"));
                list.CancelRename();
                Assert.That(list.CommitRename("renamed"), Is.False);
                list.BeginRename();
                using (SerializedObject serialized = new SerializedObject(catalog))
                {
                    serialized.FindProperty("entries").MoveArrayElement(0, 1);
                    serialized.ApplyModifiedProperties();
                }

                Assert.That(list.CommitRename("renamed"), Is.False);
                Assert.That(catalog.Entries[0].Id, Is.EqualTo("second"));
                Assert.That(catalog.Entries[1].Id, Is.EqualTo("first"));
                list.Synchronize();
                list.BeginRename();
                list.SelectProduct(0);
                Assert.That(list.CommitRename("renamed"), Is.False);
            });
        }

        [TestCase("first")]
        [TestCase("")]
        public void ProductSelection_WhenIdentityBecomesAmbiguousOrMissing_ClearsSelection(string id)
        {
            WithProductList((catalog, list) =>
            {
                list.SelectProduct(0);
                using (SerializedObject serialized = new SerializedObject(catalog))
                {
                    serialized.FindProperty("entries").GetArrayElementAtIndex(id.Length == 0 ? 0 : 1)
                        .FindPropertyRelative("id").stringValue = id;
                    serialized.ApplyModifiedProperties();
                }

                list.Synchronize();
                Assert.That(list.SelectedIndex, Is.EqualTo(-1));
            });
        }

        [Test]
        public void ProductRemoval_WhenConfirmed_RemovesOnlySelectionAndUndoRestoresData()
        {
            WithProductList((catalog, list) =>
            {
                list.SelectProduct(0);
                Undo.IncrementCurrentGroup();
                Assert.That(list.RemoveSelectedProduct(_ => true), Is.True);
                Undo.FlushUndoRecordObjects();
                Assert.That(catalog.Entries.Count, Is.EqualTo(1));
                Assert.That(catalog.Entries[0].Id, Is.EqualTo("second"));
                Assert.That(list.SelectedIndex, Is.EqualTo(-1));
                Undo.PerformUndo();
                list.Synchronize();
                Assert.That(catalog.Entries.Count, Is.EqualTo(2));
                Assert.That(catalog.Entries[0].Id, Is.EqualTo("first"));
                Assert.That(list.SelectedIndex, Is.EqualTo(-1));
            });
        }

        [Test]
        public void ProductRemoval_WhenCanceledOrCatalogChanges_DoesNotDelete()
        {
            WithProductList((catalog, list) =>
            {
                list.SelectProduct(0);
                Assert.That(list.RemoveSelectedProduct(_ => false), Is.False);
                Assert.That(catalog.Entries.Count, Is.EqualTo(2));
                Assert.That(list.RemoveSelectedProduct(_ =>
                {
                    using (SerializedObject serialized = new SerializedObject(catalog))
                    {
                        serialized.FindProperty("entries").MoveArrayElement(0, 1);
                        serialized.ApplyModifiedProperties();
                    }

                    return true;
                }), Is.False);
                Assert.That(catalog.Entries.Count, Is.EqualTo(2));
                list.Synchronize();
                Assert.That(list.SelectedIndex, Is.EqualTo(1));
            });
        }

        [Test]
        public void ProductSelection_WhenCatalogChangesOrIsDisposed_ClearsOldOwner()
        {
            WithProductList((catalog, list) =>
            {
                list.SelectProduct(0);
                IAPCatalog other = ScriptableObject.CreateInstance<IAPCatalog>();
                try
                {
                    list.Bind(other);
                    list.Synchronize();
                    Assert.That(list.SelectedIndex, Is.EqualTo(-1));
                    list.Dispose();
                    list.Dispose();
                    list.Bind(catalog);
                    list.Synchronize();
                    Assert.That(list.SelectedIndex, Is.EqualTo(-1));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(other);
                }
            });
        }

        [Test]
        public void ProductWarnings_WhenInvalidated_UseRuntimeValidationAndDuplicateStoreIds()
        {
            WithProductList((catalog, list) =>
            {
                using (SerializedObject serialized = new SerializedObject(catalog))
                {
                    SerializedProperty entries = serialized.FindProperty("entries");
                    entries.GetArrayElementAtIndex(0).FindPropertyRelative("fallbackPrice").doubleValue = -1;
                    entries.GetArrayElementAtIndex(0).FindPropertyRelative("googlePlayId").stringValue = "store";
                    entries.GetArrayElementAtIndex(1).FindPropertyRelative("googlePlayId").stringValue = "store";
                    serialized.ApplyModifiedProperties();
                }

                list.Synchronize();
                Array rows = (Array)GetProductListField(list, "_rowSnapshots");
                string first = (string)rows.GetValue(0).GetType().GetProperty("Warning")
                    .GetValue(rows.GetValue(0));
                string second = (string)rows.GetValue(1).GetType().GetProperty("Warning")
                    .GetValue(rows.GetValue(1));
                StringAssert.Contains("finite and non-negative", first);
                StringAssert.Contains("Google Play ID is duplicated", second);
            });
        }

        private const System.Reflection.BindingFlags PrivateInstance =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

        private static object GetProductListField(IAPProductListGUI list, string name)
        {
            return typeof(IAPProductListGUI).GetField(name, PrivateInstance).GetValue(list);
        }

        private static void SetProductListField(IAPProductListGUI list, string name, object value)
        {
            typeof(IAPProductListGUI).GetField(name, PrivateInstance).SetValue(list, value);
        }

        private static void WithProductList(Action<IAPCatalog, IAPProductListGUI> test)
        {
            IAPCatalog catalog = ScriptableObject.CreateInstance<IAPCatalog>();
            IAPProductListGUI list = new IAPProductListGUI();
            try
            {
                using (SerializedObject serialized = new SerializedObject(catalog))
                {
                    SerializedProperty entries = serialized.FindProperty("entries");
                    entries.arraySize = 2;
                    entries.GetArrayElementAtIndex(0).FindPropertyRelative("id").stringValue = "first";
                    entries.GetArrayElementAtIndex(1).FindPropertyRelative("id").stringValue = "second";
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                list.Bind(catalog);
                list.Synchronize();
                test(catalog, list);
            }
            finally
            {
                list.Dispose();
                Undo.ClearUndo(catalog);
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void ManagerSelection_DoesNotChooseAmongMultipleOwnersOrRecoverAfterClear()
        {
            string firstPath = AssetDatabase.GenerateUniqueAssetPath("Assets/OwnerSelectionFirst.asset");
            string secondPath = AssetDatabase.GenerateUniqueAssetPath("Assets/OwnerSelectionSecond.asset");
            IAPConfiguration first = ScriptableObject.CreateInstance<IAPConfiguration>();
            IAPConfiguration second = ScriptableObject.CreateInstance<IAPConfiguration>();
            IAPManagerWindow window = null;
            try
            {
                AssetDatabase.CreateAsset(first, firstPath);
                AssetDatabase.CreateAsset(second, secondPath);
                window = ScriptableObject.CreateInstance<IAPManagerWindow>();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var selection = typeof(IAPManagerWindow).GetField("_configuration", flags);
                Assert.That(selection.GetValue(window), Is.Null);
                selection.SetValue(window, first);
                AssetDatabase.DeleteAsset(firstPath);
                typeof(IAPManagerWindow).GetMethod("RefreshNow", flags).Invoke(window, null);
                Assert.That((UnityEngine.Object)selection.GetValue(window) == null, Is.True);
                selection.SetValue(window, null);
                typeof(IAPManagerWindow).GetMethod("OnDisable", flags).Invoke(window, null);
                typeof(IAPManagerWindow).GetMethod("OnEnable", flags).Invoke(window, null);
                Assert.That(selection.GetValue(window), Is.Null);
            }
            finally
            {
                if (window != null) UnityEngine.Object.DestroyImmediate(window);
                AssetDatabase.DeleteAsset(firstPath);
                AssetDatabase.DeleteAsset(secondPath);
            }
        }

        [Test]
        public void ProcessorTemplate_IsEditableAndFailClosed()
        {
            string source = IAPImplementationAssetCreator
                .CreateProcessorTemplate("GamePurchaseProcessor");

            StringAssert.Contains(
                "class GamePurchaseProcessor : " +
                "UnityIAPPurchaseProcessorFactoryAsset",
                source);
            StringAssert.Contains("CreateProcessor(", source);
            StringAssert.Contains("IServiceProvider services", source);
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
                "UnityIAPServerVerificationFactoryAsset",
                source);
            StringAssert.Contains("CreateVerifier(", source);
            StringAssert.Contains("IServiceProvider services", source);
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

        [TestCase("Assets/Game/Runtime/IAP/GameVerifier.cs", true)]
        [TestCase("Assets/Game/IAP/GameVerifier.cs", false)]
        [TestCase("Assets/Game/Editor/GameVerifier.cs", false)]
        [TestCase("Assets/Game/Tests/GameVerifier.cs", false)]
        [TestCase("Packages/com.game/GameVerifier.cs", false)]
        public void GeneratedImplementationPath_RequiresRuntimeAssetsFolder(
            string path,
            bool expected)
        {
            Assert.That(
                IAPImplementationAssetCreator.IsRuntimeImplementationPath(
                    path),
                Is.EqualTo(expected));
        }

        [Test]
        public void CreatableTypes_RejectNestedTestImplementations()
        {
            Assert.That(
                IAPImplementationAssetCreator.IsCreatableImplementationType(
                    typeof(NestedVerificationFactory),
                    typeof(UnityIAPServerVerificationFactoryAsset)),
                Is.False);
        }

        [Test]
        public void PurchaseSimulation_WithoutHandler_FailsClosed()
        {
            Func<
                IAPProductSnapshot,
                CancellationToken,
                Task<IAPEditorPurchaseSimulation.Decision>> previous =
                    IAPEditorPurchaseSimulation.SetHandler(null);

            try
            {
                InvalidOperationException exception =
                    Assert.ThrowsAsync<InvalidOperationException>(
                        async () => await IAPEditorPurchaseSimulation
                            .RequestAsync(
                                CreateProduct(),
                                CancellationToken.None).ConfigureAwait(false));
                StringAssert.Contains(
                    "simulator is not available",
                    exception.Message);
            }
            finally
            {
                IAPEditorPurchaseSimulation.SetHandler(previous);
            }
        }

        [Test]
        public async Task PurchaseSimulation_ForwardsProductAndDecision()
        {
            IAPProductSnapshot received = null;
            Func<
                IAPProductSnapshot,
                CancellationToken,
                Task<IAPEditorPurchaseSimulation.Decision>> previous =
                    IAPEditorPurchaseSimulation.SetHandler(
                        (product, _) =>
                        {
                            received = product;
                            return Task.FromResult(
                                IAPEditorPurchaseSimulation.Decision
                                    .Confirmed);
                        });

            try
            {
                IAPProductSnapshot expected = CreateProduct();
                IAPEditorPurchaseSimulation.Decision decision =
                    await IAPEditorPurchaseSimulation.RequestAsync(
                        expected,
                        CancellationToken.None);

                Assert.That(received, Is.SameAs(expected));
                Assert.That(
                    decision,
                    Is.EqualTo(
                        IAPEditorPurchaseSimulation.Decision.Confirmed));
            }
            finally
            {
                IAPEditorPurchaseSimulation.SetHandler(previous);
            }
        }

        [Test]
        public void PurchaseSimulation_OrderHasNoRealStoreProof()
        {
            IAPStoreOrder order =
                IAPEditorPurchaseSimulation.CreateOrder("premium_access");

            Assert.That(order.Token, Is.Not.Empty);
            Assert.That(order.Order.ProductIds,
                Is.EqualTo(new[] { "premium_access" }));
            Assert.That(
                order.Order.Platform,
                Is.EqualTo(IAPEditorPurchaseSimulation.Platform));
            Assert.That(order.Order.Receipt, Is.Empty);
            Assert.That(order.Order.AppleJwsRepresentation, Is.Empty);
            Assert.That(order.Order.RequiresConfirmation, Is.True);
            Assert.That(order.Order.IsRestored, Is.False);
        }

        [Test]
        public void PurchaseSimulationAssets_WhenImported_FormGameViewOverlay()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                SimulationAssetFolder + "IAPPurchaseSimulation.prefab");
            VisualTreeAsset template =
                AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                    SimulationAssetFolder +
                    "IAPPurchaseSimulation.uxml");
            StyleSheet style = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                SimulationAssetFolder + "IAPPurchaseSimulation.uss");

            Assert.That(prefab, Is.Not.Null);
            Assert.That(template, Is.Not.Null);
            Assert.That(style, Is.Not.Null);

            Assert.That(
                GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(
                    prefab),
                Is.Zero);

            TemplateContainer content = template.Instantiate();
            Assert.That(content.Q<VisualElement>("surface"), Is.Not.Null);
            Assert.That(content.Q<Label>("product-title"), Is.Not.Null);
            Assert.That(content.Q<Label>("product-price"), Is.Not.Null);
            Assert.That(
                content.Q<ScrollView>("purchase-scroll"),
                Is.Not.Null);
            Assert.That(content.Q<Button>("cancel-button"), Is.Not.Null);
            Assert.That(content.Q<Button>("buy-button"), Is.Not.Null);
            Assert.That(
                content.Q<Label>("cancel-button-label"),
                Is.Not.Null);
            Assert.That(
                content.Q<Label>("buy-button-label"),
                Is.Not.Null);
        }

        [Test]
        public void ProductOptions_WhenReadRepeatedly_ReuseCachedSnapshot()
        {
            IAPCatalogEditorUtility.Invalidate();
            int initialDiscoveryCount =
                IAPCatalogEditorUtility.ProductDiscoveryCount;
            Assert.That(
                IAPCatalogEditorUtility.TryGetCachedProductOptions(out _),
                Is.False);
            Assert.That(
                IAPCatalogEditorUtility.ProductDiscoveryCount,
                Is.EqualTo(initialDiscoveryCount));

            IAPCatalogEditorUtility.ProductOption[] first =
                IAPCatalogEditorUtility.GetProductOptions();
            Assert.That(
                IAPCatalogEditorUtility.ProductDiscoveryCount,
                Is.EqualTo(initialDiscoveryCount + 1));

            for (int index = 0; index < 20; index++)
            {
                Assert.That(
                    IAPCatalogEditorUtility.GetProductOptions(),
                    Is.SameAs(first));
            }

            Assert.That(
                IAPCatalogEditorUtility.ProductDiscoveryCount,
                Is.EqualTo(initialDiscoveryCount + 1));
            Assert.That(
                IAPCatalogEditorUtility.TryGetCachedProductOptions(
                    out IAPCatalogEditorUtility.ProductOption[] cached),
                Is.True);
            Assert.That(cached, Is.SameAs(first));
        }

        [Test]
        public void ProductIdState_WhenLoadingOrDuplicated_UsesDistinctState()
        {
            Assert.That(
                IAPProductIdPropertyDrawer.ResolveState(
                    false,
                    false,
                    "premium_access",
                    0),
                Is.EqualTo(EditorUiProperty.SelectorState.Loading));
            Assert.That(
                IAPProductIdPropertyDrawer.ResolveState(
                    false,
                    true,
                    "premium_access",
                    2),
                Is.EqualTo(EditorUiProperty.SelectorState.Ambiguous));
            Assert.That(
                IAPProductIdPropertyDrawer.IsOptionSelectable(1),
                Is.True);
            Assert.That(
                IAPProductIdPropertyDrawer.IsOptionSelectable(2),
                Is.False);
        }

        private static IAPProductSnapshot CreateProduct()
        {
            return new IAPProductSnapshot(
                "premium_access",
                IAPProductType.NonConsumable,
                IAPProductAvailability.Available,
                "Premium Access",
                "Unlock premium content.",
                "$4.99",
                4.99m,
                "USD");
        }

        private sealed class NestedVerificationFactory :
            UnityIAPServerVerificationFactoryAsset
        {
            public override UnityArchitect.Systems.IAP.IIAPPurchaseVerifier
                CreateVerifier(System.IServiceProvider services)
            {
                return null;
            }
        }
    }
}
