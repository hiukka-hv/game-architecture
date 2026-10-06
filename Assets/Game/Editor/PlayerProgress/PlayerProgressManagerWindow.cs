using System;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;
using Game.Persistent;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Save.Editor;

namespace Game.Editor
{
    public sealed class PlayerProgressManagerWindow : EditorWindow
    {
        [SerializeField] private PlayerCloudConfig config;
        [SerializeField] private PlayerProgressCloudConfig cloud;
        private PlayerProgressEditorUtility _cache;
        private SerializedObject _serializedConfig;
        private UnityEditor.Editor _cloudEditor;
        private Vector2 _scroll;
        private string _creationError;
        [SerializeField] private string playerId;
        private IApplication _lookupApplication;
        private PlayerProgressEditorLookupRegistry _lookupRegistry;
        private PlayerProgressEditorLookupController _lookup;
        private PlayerProgressCloudReadResult _displayedResult;
        private string[] _candidateLabels = Array.Empty<string>();
        private int _candidateIndex;
        private UnityApplicationBootstrap _runtimeBootstrap;
        private GamePlayerProgressQaSessionService _qa;
        private IApplicationRouteRestart _routes;
        private CancellationTokenSource _runtimeCancellation;
        private Task _runtimePending = Task.CompletedTask;
        private string _lookupError;

        [MenuItem("Tools/Unity Architect/Player Progress/Player Progress Manager")]
        public static void Open()
        {
            GetWindow<PlayerProgressManagerWindow>().Show();
        }

        internal static void Open(PlayerProgressCloudConfig selectedCloud)
        {
            PlayerProgressManagerWindow window = GetWindow<PlayerProgressManagerWindow>();
            window.config = null;
            window.cloud = selectedCloud;
            window.RebuildSelection();
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Player Progress");
            minSize = new Vector2(240f, 300f);
            _cache = new PlayerProgressEditorUtility();
            _cache.Changed += OnCacheChanged;
            ApplicationBuilder builder = new ApplicationBuilder();
            new UnityLoggingModule().ConfigureServices(builder.Services);
            new UnityMainThreadModule().ConfigureServices(builder.Services);
            _lookupApplication = builder.Build();
            _lookupRegistry = new PlayerProgressEditorLookupRegistry();
            _lookup = new PlayerProgressEditorLookupController(
                _lookupApplication.Services.GetRequiredService<IMainThreadDispatcher>());
            _runtimeCancellation = new CancellationTokenSource();
            EditorApplication.update += OnEditorUpdate;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            RebuildSelection();
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            _runtimeCancellation?.Cancel();
            _lookup?.Dispose();
            _ = ReleaseLookupAsync(_lookup?.Pending ?? Task.CompletedTask, _runtimePending,
                _lookupRegistry, _lookupApplication, _runtimeCancellation);
            _lookup = null;
            _lookupRegistry = null;
            _lookupApplication = null;
            _runtimeCancellation = null;
            _cache?.Dispose();
            _cache = null;
            _serializedConfig?.Dispose();
            _serializedConfig = null;
            DestroyCloudEditor();
        }

        private void OnGUI()
        {
            if (_cache == null)
            {
                return;
            }
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorUiLayout.DrawPageHeader("Player Progress", "Configure cloud storage and platform login choices.");
            if (EditorUiLayout.CompactButton("Refresh"))
            {
                _cache.Invalidate();
            }
            if (!PlayerProgressEditorUtility.CanEdit)
            {
                EditorGUILayout.HelpBox("Configuration is read-only during Play Mode, compilation and import.",
                    MessageType.Info);
            }
            using (new EditorGUI.DisabledScope(!PlayerProgressEditorUtility.CanEdit))
            {
                DrawConfiguration();
                EditorGUILayout.HelpBox(_cache.Summary, MessageType.Info);
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                EditorUiLayout.DrawSectionHeader("Cloud backend");
                PlayerProgressCloudConfig next = (PlayerProgressCloudConfig)EditorGUILayout.ObjectField(
                    cloud, typeof(PlayerProgressCloudConfig), false);
                if (next != cloud)
                {
                    AssignCloud(next);
                }
                if (EditorUiLayout.CompactButton("Create cloud…"))
                {
                    GenericMenu menu = new GenericMenu();
                    foreach (Type type in _cache.CloudTypes)
                    {
                        Type selectedType = type;
                        menu.AddItem(new GUIContent(type.FullName), false, () => CreateCloud(selectedType));
                    }
                    if (_cache.CloudTypes.Length == 0)
                    {
                        menu.AddDisabledItem(new GUIContent("No cloud implementations available"));
                    }
                    menu.ShowAsContext();
                }
                if (cloud != null)
                {
                    if (EditorUiLayout.CompactButton("Open cloud Inspector"))
                    {
                        Selection.activeObject = cloud;
                    }
                    _cloudEditor?.OnInspectorGUI();
                }
            }
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawPlayerLookup();
            EditorUiLayout.DrawSectionHeader("Validation and runtime setup");
            if (!string.IsNullOrEmpty(_cache.ValidationError))
            {
                EditorGUILayout.HelpBox(_cache.ValidationError, MessageType.Error);
            }
            if (!string.IsNullOrEmpty(_creationError))
            {
                EditorGUILayout.HelpBox(_creationError, MessageType.Error);
            }
            EditorGUILayout.HelpBox("Assign the application config in the Player Account installer. " +
                "Login, save and restore are performed in the game. Cloud restore asks the player " +
                "and reloads through Init. Local checkpoints and cloud auto-save are separate.", MessageType.Info);
            if (EditorUiLayout.CompactButton("Open Save Manager"))
            {
                SaveManagerWindow.Open();
            }
            EditorGUILayout.EndScrollView();
            EditorUiLayout.DrawStatus(PlayerProgressEditorUtility.CanEdit ? "Ready" : "Read-only");
        }

        private void DrawConfiguration()
        {
            EditorUiLayout.DrawSectionHeader("Application config");
            PlayerCloudConfig next = (PlayerCloudConfig)EditorGUILayout.ObjectField(
                config, typeof(PlayerCloudConfig), false);
            if (next != config)
            {
                SelectConfig(next);
            }
            if (config == null)
            {
                EditorGUILayout.HelpBox("Choose an application config explicitly. Editing a cloud alone " +
                    "does not assign it to the application.", MessageType.Info);
                if (_cache.Configs.Length > 0 && EditorUiLayout.CompactButton("Choose existing config…"))
                {
                    GenericMenu menu = new GenericMenu();
                    foreach (PlayerCloudConfig candidate in _cache.Configs)
                    {
                        PlayerCloudConfig selected = candidate;
                        menu.AddItem(new GUIContent(AssetDatabase.GetAssetPath(candidate)), false, () =>
                        {
                            SelectConfig(selected);
                            Repaint();
                        });
                    }
                    menu.ShowAsContext();
                }
            }
            else if (EditorUiLayout.CompactButton("Open config Inspector"))
            {
                Selection.activeObject = config;
            }
            if (EditorUiLayout.CompactButton("Create app config…"))
            {
                ScriptableObject created = CreateConfig(typeof(PlayerCloudConfig));
                if (created != null)
                {
                    config = (PlayerCloudConfig)created;
                    cloud = config.SelectedCloud;
                    RebuildSelection();
                }
            }
        }

        internal PlayerCloudConfig SelectedConfig => config;
        internal PlayerProgressCloudConfig SelectedCloud => cloud;

        internal void SelectConfig(PlayerCloudConfig selected)
        {
            config = selected;
            cloud = config == null ? null : config.SelectedCloud;
            RebuildSelection();
        }

        internal void AssignCloud(PlayerProgressCloudConfig next)
        {
            if (!PlayerProgressEditorUtility.CanEdit)
            {
                return;
            }
            if (_serializedConfig != null)
            {
                _serializedConfig.Update();
                _serializedConfig.FindProperty("selectedCloud").objectReferenceValue = next;
                _serializedConfig.ApplyModifiedProperties();
            }
            cloud = next;
            RebuildSelection();
        }

        private void CreateCloud(Type type)
        {
            ScriptableObject created = CreateConfig(type);
            if (created != null)
            {
                AssignCloud((PlayerProgressCloudConfig)created);
            }
        }

        private ScriptableObject CreateConfig(Type type)
        {
            if (!PlayerProgressEditorUtility.CanEdit)
            {
                return null;
            }
            string path = EditorUtility.SaveFilePanelInProject("Create player cloud config",
                type.Name, "asset", "Choose a new asset path. Existing files will not be overwritten.");
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }
            try
            {
                ScriptableObject asset = PlayerProgressEditorUtility.CreateAsset(type, path);
                _creationError = null;
                _cache.Invalidate();
                return asset;
            }
            catch (Exception error)
            {
                _creationError = error.Message;
                return null;
            }
        }

        private void RebuildSelection()
        {
            _serializedConfig?.Dispose();
            _serializedConfig = config == null ? null : new SerializedObject(config);
            DestroyCloudEditor();
            if (cloud != null)
            {
                _cloudEditor = UnityEditor.Editor.CreateEditor(cloud);
                if (_cloudEditor is PlayerProgressCloudConfigEditor cloudEditor)
                {
                    cloudEditor.ShowManagerButton = false;
                }
            }
            _cache?.SelectCloud(cloud);
            _lookup?.Invalidate();
        }

        private void OnCacheChanged()
        {
            if (config != null && config.SelectedCloud != cloud)
            {
                cloud = config.SelectedCloud;
                RebuildSelection();
            }
            Repaint();
        }

        private void DrawPlayerLookup()
        {
            EditorUiLayout.DrawSectionHeader("Player lookup and QA copy");
            playerId = EditorGUILayout.TextField("Player ID", playerId);
            IPlayerProgressEditorLookupProvider provider;
            try
            {
                provider = _lookupRegistry.Resolve(cloud);
            }
            catch (Exception error)
            {
                EditorGUILayout.HelpBox(error.Message, MessageType.Error);
                return;
            }
            using (new EditorGUI.DisabledScope(_lookup.IsBusy))
            {
                provider?.DrawSettings(cloud);
            }
            _lookup.SelectContext((cloud == null ? "none" : cloud.GetInstanceID().ToString()) +
                "/" + playerId + "/" + provider?.ContextId);
            string unavailable = provider == null ? "This cloud has no Editor lookup adapter." :
                provider.UnavailableReason;
            if (!string.IsNullOrEmpty(unavailable))
            {
                EditorGUILayout.HelpBox(unavailable, MessageType.Info);
            }
            using (new EditorGUI.DisabledScope(_lookup.IsBusy || !string.IsNullOrEmpty(unavailable) ||
                EditorApplication.isCompiling || EditorApplication.isUpdating))
            {
                if (GUILayout.Button("Fetch player snapshots"))
                {
                    FetchPlayer(provider);
                }
            }
            if (_lookup.IsBusy && GUILayout.Button("Cancel lookup"))
            {
                _lookup.Invalidate();
            }
            if (!string.IsNullOrEmpty(_lookup.Error))
            {
                EditorGUILayout.HelpBox(_lookup.Error, MessageType.Error);
            }
            CaptureCandidateLabels();
            PlayerProgressCloudCandidate candidate = null;
            if (_displayedResult != null)
            {
                EditorGUILayout.LabelField("Lookup status", _displayedResult.Status.ToString());
                if (_candidateLabels.Length > 0)
                {
                    _candidateIndex = EditorGUILayout.Popup("Snapshot", _candidateIndex, _candidateLabels);
                    if (_candidateIndex > 0)
                    {
                        candidate = _displayedResult.Candidates[_candidateIndex - 1];
                    }
                }
                if (candidate != null)
                {
                    EditorGUILayout.LabelField("Snapshot ID", candidate.Snapshot.Id);
                    EditorGUILayout.LabelField("Sections", candidate.Snapshot.Sections.Count.ToString());
                    foreach (PlayerProgressSection section in candidate.Snapshot.Sections)
                    {
                        EditorGUILayout.LabelField(section.Id,
                            "Schema " + section.SchemaVersion + ", " + section.PayloadSize + " bytes");
                    }
                }
            }
            EditorGUILayout.HelpBox("Fetch reads the complete snapshot. Use a local copy in Play Mode to " +
                "restart through Init. QA changes stay in a separate local profile; entering an ID does not " +
                "sign in as that player. Game features remain available.", MessageType.Info);
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying || !_runtimePending.IsCompleted))
            {
                if (GUILayout.Button("Connect running game"))
                {
                    ConnectRunningGame();
                }
            }
            bool connected = EditorApplication.isPlaying && _runtimeBootstrap != null && _qa != null;
            if (connected)
            {
                EditorGUILayout.LabelField("QA state", _qa.HasPendingReload ? "Recovery required" :
                    _qa.IsActive ? "Local QA copy active" : "Normal game profile");
                if ((_qa.IsActive || _qa.HasPendingReload) && _qa.SourceProfile != null)
                {
                    EditorGUILayout.LabelField("Source Player ID", _qa.SourceProfile.SubjectId);
                }
            }
            using (new EditorGUI.DisabledScope(!connected || _qa.IsBusy || _qa.HasPendingReload ||
                _qa.IsActive || candidate == null || !_runtimePending.IsCompleted || _lookup.IsBusy))
            {
                if (GUILayout.Button("Use local copy and restart Init"))
                {
                    RunQaAction(() => _qa.EnterAsync(_routes, _displayedResult.Profile, candidate.Snapshot,
                        _runtimeCancellation.Token));
                }
            }
            using (new EditorGUI.DisabledScope(!connected || _qa.IsBusy || !_qa.IsActive ||
                _qa.HasPendingReload || !_runtimePending.IsCompleted))
            {
                if (GUILayout.Button("Exit QA and restore previous profile"))
                {
                    RunQaAction(() => _qa.ExitAsync(_routes, _runtimeCancellation.Token));
                }
            }
            using (new EditorGUI.DisabledScope(!connected || _qa.IsBusy || !_qa.HasPendingReload ||
                !_runtimePending.IsCompleted))
            {
                if (GUILayout.Button("Retry QA transition"))
                {
                    RunQaAction(() => _qa.RetryAsync(_runtimeCancellation.Token));
                }
            }
            if (!string.IsNullOrEmpty(_lookupError))
            {
                EditorGUILayout.HelpBox(_lookupError, MessageType.Error);
            }
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
        }

        private void CaptureCandidateLabels()
        {
            if (ReferenceEquals(_displayedResult, _lookup.Result))
            {
                return;
            }
            _displayedResult = _lookup.Result;
            _candidateIndex = 0;
            _candidateLabels = _displayedResult == null || _displayedResult.Candidates.Count == 0 ?
                Array.Empty<string>() : new string[_displayedResult.Candidates.Count + 1];
            if (_candidateLabels.Length > 0)
            {
                _candidateLabels[0] = "Choose a snapshot";
            }
            for (int index = 1; index < _candidateLabels.Length; index++)
            {
                _candidateLabels[index] = _displayedResult.Candidates[index - 1].Reference.CandidateId;
            }
        }

        private async void FetchPlayer(IPlayerProgressEditorLookupProvider provider)
        {
            try
            {
                _lookupError = null;
                await _lookup.FetchAsync(provider, cloud, playerId);
            }
            catch (Exception error)
            {
                _lookupError = error.Message;
            }
            if (this != null)
            {
                Repaint();
            }
        }

        private void ConnectRunningGame()
        {
            _qa = null;
            _routes = null;
            _runtimeBootstrap = null;
            try
            {
                UnityApplicationBootstrap[] hosts = UnityEngine.Object.FindObjectsByType<UnityApplicationBootstrap>(
                    FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                if (hosts.Length != 1 || hosts[0].Application == null)
                {
                    throw new InvalidOperationException("Start the game from Bootstrap and wait for startup.");
                }
                IServiceProvider services = hosts[0].Application.Services;
                _qa = services.GetRequiredService<ISharedServiceProvider>()
                    .GetRequiredService<GamePlayerProgressQaSessionService>();
                _routes = services.GetRequiredService<IApplicationRouteRestart>();
                _runtimeBootstrap = hosts[0];
                _lookupError = null;
            }
            catch (Exception error)
            {
                _lookupError = error.Message;
            }
        }

        private async void RunQaAction(Func<Task> action)
        {
            try
            {
                _lookupError = null;
                _runtimePending = action();
                await _runtimePending;
            }
            catch (Exception)
            {
                _lookupError = "QA transition failed or was canceled. Check game diagnostics; " +
                    "retry recovery when available before loading another copy.";
            }
            if (this != null)
            {
                Repaint();
            }
        }

        private void OnEditorUpdate()
        {
            if (_lookup != null && (_lookup.IsBusy || !_runtimePending.IsCompleted ||
                (EditorApplication.isPlaying && _runtimeBootstrap != null)))
            {
                Repaint();
            }
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            _qa = null;
            _routes = null;
            _runtimeBootstrap = null;
            Repaint();
        }

        private static async Task ReleaseLookupAsync(Task lookup, Task runtime,
            PlayerProgressEditorLookupRegistry registry, IApplication application, CancellationTokenSource cancellation)
        {
            try
            {
                await Task.WhenAll(lookup, runtime);
            }
            catch (Exception)
            {
                // Owning controllers report operation failures; disposal still releases Editor resources.
            }
            finally
            {
                try
                {
                    registry?.Dispose();
                }
                finally
                {
                    application?.Dispose();
                    cancellation?.Dispose();
                }
            }
        }

        private void DestroyCloudEditor()
        {
            if (_cloudEditor != null)
            {
                DestroyImmediate(_cloudEditor);
                _cloudEditor = null;
            }
        }
    }
}
