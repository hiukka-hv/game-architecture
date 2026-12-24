using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Mission
{
    [DisallowMultipleComponent]
    public sealed class MissionHudView : MonoBehaviour
    {
        [SerializeField]
        private MonoBehaviour timerText;

        [SerializeField]
        private MonoBehaviour objectiveText;

        public void ValidateConfiguration()
        {
            _ = Resolve(timerText, nameof(timerText));
            _ = Resolve(objectiveText, nameof(objectiveText));
        }

        public void SetTimerText(string value) => Resolve(timerText, nameof(timerText)).SetLiteralText(value);

        public void SetObjectiveText(string value) =>
            Resolve(objectiveText, nameof(objectiveText)).SetLiteralText(value);

        private IUiTextContent Resolve(MonoBehaviour value, string fieldName) =>
            value as IUiTextContent
            ?? throw new InvalidOperationException(
                $"Mission HUD '{name}' field '{fieldName}' must implement {nameof(IUiTextContent)}.");
    }
}
