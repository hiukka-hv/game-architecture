using UnityEditor;
using UnityEngine;

namespace UnityArchitect.GameFlow.Editor
{
    [CustomEditor(typeof(GameFlowPipelineConfig))]
    public sealed class GameFlowPipelineConfigEditor :
        UnityEditor.Editor
    {
        private GameFlowPipelineAuthoringView _view;

        private void OnEnable()
        {
            _view =
                new GameFlowPipelineAuthoringView(
                    serializedObject);
        }

        private void OnDisable()
        {
            _view?.Dispose();
            _view = null;
        }

        public override void OnInspectorGUI()
        {
            if (_view == null || target == null)
            {
                return;
            }

            serializedObject.Update();
            _view.Draw((GameFlowPipelineConfig)target);
            serializedObject.ApplyModifiedProperties();
        }
    }
}
