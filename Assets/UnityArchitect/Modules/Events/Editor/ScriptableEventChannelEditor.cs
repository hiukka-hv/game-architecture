using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    [CustomEditor(typeof(ScriptableEventChannelBase), true)]
    internal sealed class ScriptableEventChannelEditor : UnityEditor.Editor
    {
        private ScriptableSubscriberInfo[] _subscribers =
            System.Array.Empty<ScriptableSubscriberInfo>();
        private int _cachedVersion = int.MinValue;
        private bool _showSubscribers = true;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                DrawDefaultInspector();
            }
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space();
            DrawRuntimeDiagnostics();
        }

        private void DrawRuntimeDiagnostics()
        {
            var channel = (ScriptableEventChannelBase)target;

            EditorGUILayout.LabelField(
                "Runtime Diagnostics",
                EditorStyles.boldLabel);

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "Active subscribers are available in Play Mode. " +
                    "Disabled listeners are not subscribed.",
                    MessageType.Info);
                return;
            }

            int version = channel.SubscriptionVersion;
            if (version != _cachedVersion)
            {
                Refresh(channel, version);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _showSubscribers = EditorGUILayout.Foldout(
                    _showSubscribers,
                    $"Active Subscribers ({_subscribers.Length})",
                    true);

                if (GUILayout.Button("Refresh", GUILayout.Width(70f)))
                {
                    Refresh(channel, channel.SubscriptionVersion);
                }
            }

            if (_showSubscribers)
            {
                DrawSubscribers();
            }

            if (channel is VoidEventChannel voidChannel)
            {
                EditorGUILayout.Space();
                if (GUILayout.Button("Raise Event"))
                {
                    voidChannel.Raise();
                }
            }
        }

        private void DrawSubscribers()
        {
            if (_subscribers.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "No active subscribers.",
                    MessageType.None);
                return;
            }

            for (int index = 0; index < _subscribers.Length; index++)
            {
                ScriptableSubscriberInfo subscriber =
                    _subscribers[index];

                using (new EditorGUILayout.VerticalScope(
                           EditorStyles.helpBox))
                {
                    string title =
                        string.IsNullOrEmpty(subscriber.Description)
                            ? subscriber.TargetType
                            : subscriber.Description;
                    EditorGUILayout.LabelField(
                        title,
                        EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(
                        "Handler",
                        $"{subscriber.TargetType}.{subscriber.MethodName}");
                    EditorGUILayout.LabelField(
                        "Priority",
                        subscriber.Priority.ToString());

                    if (subscriber.Owner != null)
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            using (new EditorGUI.DisabledScope(true))
                            {
                                EditorGUILayout.ObjectField(
                                    "Owner",
                                    subscriber.Owner,
                                    typeof(Object),
                                    true);
                            }

                            if (GUILayout.Button(
                                    "Ping",
                                    GUILayout.Width(48f)))
                            {
                                EditorGUIUtility.PingObject(
                                    subscriber.Owner);
                                Selection.activeObject =
                                    subscriber.Owner;
                            }
                        }
                    }
                }
            }
        }

        private void Refresh(
            ScriptableEventChannelBase channel,
            int version)
        {
            _subscribers = channel.GetSubscriberSnapshot();
            _cachedVersion = version;
        }
    }
}
