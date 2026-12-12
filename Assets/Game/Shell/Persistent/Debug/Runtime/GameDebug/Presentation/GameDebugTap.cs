using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.GameDebug
{
    /// <summary>Turns a tap on a Debug popup row that has no button of its own (a section title) into an event.</summary>
    [DisallowMultipleComponent]
    public sealed class GameDebugTap : MonoBehaviour, IPointerClickHandler
    {
        public event Action Tapped;

        public void OnPointerClick(PointerEventData eventData) => Tapped?.Invoke();
    }
}
