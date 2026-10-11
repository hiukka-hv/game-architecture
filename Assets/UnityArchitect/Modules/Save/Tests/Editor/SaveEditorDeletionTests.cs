using System;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Save.Editor;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Tests
{
    public sealed class SaveEditorDeletionTests
    {
        private SaveConfig _config;
        private string _directory;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<SaveConfig>();
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("directoryName").stringValue =
                "save-editor-delete-test-" + Guid.NewGuid().ToString("N");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _directory = _config.ResolveDirectoryPath();
            Directory.CreateDirectory(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }

            UnityEngine.Object.DestroyImmediate(_config);
        }

        [TestCase("")]
        [TestCase(".backup")]
        [TestCase(".tmp")]
        [TestCase(".bak")]
        [TestCase(".editor.backup")]
        [TestCase(".editor.tmp")]
        public async Task DeleteAll_WhenArtifactExists_PreventsRecoveryAfterReopen(string suffix)
        {
            File.WriteAllText(Path.Combine(_directory, "profile.save" + suffix), "old-progress");
            Assert.That(Invoke<string[]>("FindSaveFiles", _config), Has.Length.EqualTo(1));
            Assert.That(Invoke<int>("DeleteSaveFiles", _config), Is.EqualTo(1));
            Assert.That(Invoke<int>("DeleteSaveFiles", _config), Is.Zero);
            using (IApplication application = BuildApplication())
            {
                ISaveStorage storage = application.Services.GetRequiredService<ISaveStorage>();
                Assert.That(await storage.ExistsAsync("profile"), Is.False);
                Assert.That(await storage.TryReadAsync("profile"), Is.Null);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Delete_WhenAllArtifactsExist_RemovesOnlySelectedScope(bool singleKey)
        {
            string[] suffixes = { "", ".backup", ".tmp", ".bak", ".editor.backup", ".editor.tmp" };
            foreach (string suffix in suffixes)
            {
                File.WriteAllText(Path.Combine(_directory, "profile.save" + suffix), "old-progress");
            }

            File.WriteAllText(Path.Combine(_directory, "profile-extra.save"), "other-progress");
            File.WriteAllText(Path.Combine(_directory, "notes.txt"), "keep");
            File.WriteAllText(Path.Combine(_directory, "profile.save.backup.notes"), "keep");
            string child = Path.Combine(_directory, "other-directory");
            Directory.CreateDirectory(child);
            File.WriteAllText(Path.Combine(child, "profile.save.backup"), "keep");
            int deleted = singleKey
                ? Invoke<int>("DeleteSaveFile", _config, "profile")
                : Invoke<int>("DeleteSaveFiles", _config);
            Assert.That(deleted, Is.EqualTo(singleKey ? 6 : 7));
            Assert.That(File.ReadAllText(Path.Combine(_directory, "notes.txt")), Is.EqualTo("keep"));
            Assert.That(File.ReadAllText(Path.Combine(_directory, "profile.save.backup.notes")),
                Is.EqualTo("keep"));
            Assert.That(File.ReadAllText(Path.Combine(child, "profile.save.backup")), Is.EqualTo("keep"));
            using (IApplication application = BuildApplication())
            {
                ISaveStorage storage = application.Services.GetRequiredService<ISaveStorage>();
                Assert.That(await storage.ExistsAsync("profile"), Is.False);
                Assert.That(await storage.TryReadAsync("profile"), Is.Null);
                Assert.That(await storage.ExistsAsync("profile-extra"), Is.EqualTo(singleKey));
                if (singleKey)
                {
                    Assert.That(Encoding.UTF8.GetString(await storage.ReadAsync("profile-extra")),
                        Is.EqualTo("other-progress"));
                }
            }
        }

        [TestCase("")]
        [TestCase("../profile")]
        [TestCase("profile*")]
        public void DeleteSingle_WhenKeyInvalid_PreservesFiles(string key)
        {
            string path = Path.Combine(_directory, "profile.save");
            File.WriteAllText(path, "keep");
            Assert.Throws<ArgumentException>(() => Invoke<int>("DeleteSaveFile", _config, key));
            Assert.That(File.ReadAllText(path), Is.EqualTo("keep"));
        }

        [Test]
        public void ActiveSelection_PreservesGuidAcrossRenameAndDoesNotFallbackAfterDeleteOrClear()
        {
            Type utility = typeof(SaveManagerWindow).Assembly.GetType(
                "UnityArchitect.Platforms.Unity.Save.Editor.SaveEditorDataUtility", true);
            var flags = BindingFlags.Static | BindingFlags.NonPublic;
            string key = (string)utility.GetProperty("ActiveSelectionKey", flags).GetValue(null);
            bool hadKey = EditorPrefs.HasKey(key);
            string previous = EditorPrefs.GetString(key, string.Empty);
            var set = utility.GetMethod("SetActiveConfig", flags);
            var resolve = utility.GetMethod("FindDefaultConfig", BindingFlags.Static | BindingFlags.Public);
            string firstPath = AssetDatabase.GenerateUniqueAssetPath("Assets/SaveSelectionFirst.asset");
            string secondPath = AssetDatabase.GenerateUniqueAssetPath("Assets/SaveSelectionSecond.asset");
            string movedPath = AssetDatabase.GenerateUniqueAssetPath("Assets/SaveSelectionMoved.asset");
            SaveConfig first = ScriptableObject.CreateInstance<SaveConfig>();
            SaveConfig second = ScriptableObject.CreateInstance<SaveConfig>();
            try
            {
                AssetDatabase.CreateAsset(first, firstPath);
                AssetDatabase.CreateAsset(second, secondPath);
                EditorPrefs.DeleteKey(key);
                Assert.That(resolve.Invoke(null, null), Is.Null);
                set.Invoke(null, new object[] { first });
                Assert.That(resolve.Invoke(null, null), Is.SameAs(first));
                Assert.That(AssetDatabase.MoveAsset(firstPath, movedPath), Is.Empty);
                Assert.That(resolve.Invoke(null, null), Is.SameAs(first));
                AssetDatabase.DeleteAsset(movedPath);
                Assert.That(resolve.Invoke(null, null), Is.Null);
                set.Invoke(null, new object[] { second });
                Assert.That(resolve.Invoke(null, null), Is.SameAs(second));
                set.Invoke(null, new object[] { null });
                Assert.That(resolve.Invoke(null, null), Is.Null);
                Assert.That(EditorPrefs.HasKey(key), Is.True);
            }
            finally
            {
                if (hadKey) EditorPrefs.SetString(key, previous);
                else EditorPrefs.DeleteKey(key);
                AssetDatabase.DeleteAsset(firstPath);
                AssetDatabase.DeleteAsset(secondPath);
                AssetDatabase.DeleteAsset(movedPath);
            }
        }

        [Test]
        public void Delete_WhenDirectoryMissing_IsIdempotent()
        {
            Directory.Delete(_directory);
            Assert.That(Invoke<int>("DeleteSaveFile", _config, "profile"), Is.Zero);
            Assert.That(Invoke<int>("DeleteSaveFiles", _config), Is.Zero);
            Assert.That(Directory.Exists(_directory), Is.False);
        }

        [Test]
        public void DeleteAll_WhenCaseVariantsExist_DeletesEveryPhysicalFile()
        {
            File.WriteAllText(Path.Combine(_directory, "profile.save"), "one");
            File.WriteAllText(Path.Combine(_directory, "PROFILE.save"), "two");
            int physicalCount = Directory.GetFiles(_directory).Length;
            Assert.That(Invoke<int>("DeleteSaveFiles", _config), Is.EqualTo(physicalCount));
            Assert.That(Directory.GetFiles(_directory), Is.Empty);
        }

        [Test]
        public void Delete_WhenConfigInvalid_PreservesFiles()
        {
            string path = Path.Combine(_directory, "profile.save");
            File.WriteAllText(path, "keep");
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("directoryName").stringValue = "../invalid";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.Throws<InvalidOperationException>(() => Invoke<int>("DeleteSaveFiles", _config));
            Assert.Throws<InvalidOperationException>(
                () => Invoke<int>("DeleteSaveFile", _config, "profile"));
            Assert.That(File.ReadAllText(path), Is.EqualTo("keep"));
        }

        [Test]
        public void ManagerRefresh_WhenOnlyBackupExists_CountsItForDeleteAll()
        {
            string path = Path.Combine(_directory, "profile.save.backup");
            File.WriteAllText(path, "keep-until-confirmed");
            SaveManagerWindow window = ScriptableObject.CreateInstance<SaveManagerWindow>();
            try
            {
                Type type = typeof(SaveManagerWindow);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                type.GetField("_config", flags).SetValue(window, _config);
                type.GetMethod("RefreshEntries", flags).Invoke(window, null);
                Assert.That(type.GetField("_saveFileCount", flags).GetValue(window), Is.EqualTo(1));
                Assert.That(File.ReadAllText(path), Is.EqualTo("keep-until-confirmed"));
                Invoke<int>("DeleteSaveFiles", _config);
                type.GetMethod("RefreshEntries", flags).Invoke(window, null);
                Assert.That(type.GetField("_saveFileCount", flags).GetValue(window), Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(window);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Confirmation_WhenBusyBeforeOrAfterDialog_DoesNotDelete(bool before)
        {
            bool busy = before;
            bool deleted = false;
            Func<bool> confirm = () => { busy = true; return true; };
            Assert.Throws<InvalidOperationException>(() => Invoke<bool>("ExecuteConfirmedDeletion",
                _config, _directory, confirm, (Action)(() => deleted = true), (Func<bool>)(() => busy)));
            Assert.That(deleted, Is.False);
        }

        [Test]
        public void Confirmation_WhenCanceled_PreservesFiles()
        {
            string path = Path.Combine(_directory, "profile.save");
            File.WriteAllText(path, "keep");
            Assert.That(Invoke<bool>("ExecuteConfirmedDeletion", _config, _directory,
                (Func<bool>)(() => false), (Action)(() => Invoke<int>("DeleteSaveFiles", _config)), null), Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo("keep"));
        }

        [Test]
        public void Confirmation_WhenDirectoryChanges_PreservesOriginalData()
        {
            string path = Path.Combine(_directory, "profile.save");
            File.WriteAllText(path, "keep");
            Func<bool> confirm = () =>
            {
                using (SerializedObject serialized = new SerializedObject(_config))
                {
                    serialized.FindProperty("directoryName").stringValue = "changed-directory";
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                return true;
            };
            bool deleted = false;
            Assert.Throws<InvalidOperationException>(() => Invoke<bool>("ExecuteConfirmedDeletion",
                _config, _directory, confirm, (Action)(() => deleted = true), null));
            Assert.That(deleted, Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo("keep"));
        }

        [Test]
        public void Confirmation_WhenUnchanged_DeletesOnlyConfirmedDirectory()
        {
            string path = Path.Combine(_directory, "profile.save");
            File.WriteAllText(path, "delete");
            string other = Path.Combine(_directory, "other");
            Directory.CreateDirectory(other);
            string otherPath = Path.Combine(other, "profile.save");
            File.WriteAllText(otherPath, "keep");
            Assert.That(Invoke<bool>("ExecuteConfirmedDeletion", _config, _directory,
                (Func<bool>)(() => true), (Action)(() => Invoke<int>("DeleteSaveFiles", _config)), null), Is.True);
            Assert.That(File.Exists(path), Is.False);
            Assert.That(File.ReadAllText(otherPath), Is.EqualTo("keep"));
        }

        [Test]
        public void DefaultConfig_WhenAmbiguous_RequiresExplicitSelection()
        {
            SaveConfig other = ScriptableObject.CreateInstance<SaveConfig>();
            try
            {
                Assert.That(Invoke<SaveConfig>("ResolveDefaultConfig", (object)Array.Empty<SaveConfig>()), Is.Null);
                Assert.That(Invoke<SaveConfig>("ResolveDefaultConfig", (object)new[] { _config }), Is.SameAs(_config));
                Assert.That(Invoke<SaveConfig>("ResolveDefaultConfig", (object)new[] { _config, other }), Is.Null);
                Assert.That(Invoke<SaveConfig>("ResolveDefaultConfig", (object)new[] { other, _config }), Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(other);
            }
        }

        private IApplication BuildApplication()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new SaveModule());
            builder.Modules.Add(new UnitySaveModule(_config));
            return builder.Build();
        }

        private static T Invoke<T>(string name, params object[] arguments)
        {
            Type utility = typeof(SaveManagerWindow).Assembly.GetType(
                "UnityArchitect.Platforms.Unity.Save.Editor.SaveEditorDataUtility", true);
            MethodInfo method = utility.GetMethod(name, BindingFlags.Public | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            try
            {
                return (T)method.Invoke(null, arguments);
            }
            catch (TargetInvocationException exception) when (exception.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
                throw;
            }
        }
    }
}
