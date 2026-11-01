using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AIPlaytester.Runtime
{
    public sealed class AgentRuntimeDriver : MonoBehaviour
    {
        private PointerEventData activePointer;
        private GameObject activePress, activeDrag;

        private void OnDisable()
        {
            if (activePointer == null) return;
            activePointer.eligibleForClick = false;
            try
            {
                if (activePress != null) ExecuteEvents.Execute(activePress, activePointer, ExecuteEvents.pointerUpHandler);
                if (activeDrag != null && activePointer.dragging) ExecuteEvents.Execute(activeDrag, activePointer, ExecuteEvents.endDragHandler);
            }
            finally { activePointer = null; activePress = activeDrag = null; }
        }
        public static AgentRuntimeDriver Create()
        {
            var go = new GameObject("Unity AI Workspace Runtime Driver");
            go.hideFlags = HideFlags.DontSave;
            DontDestroyOnLoad(go);
            return go.AddComponent<AgentRuntimeDriver>();
        }

        public void Capture(Func<bool> allowed, Action<Texture2D, Exception> done, float delay = 0)
        {
            StartCoroutine(CaptureFrame(allowed, done, delay));
        }

        private IEnumerator CaptureFrame(Func<bool> allowed, Action<Texture2D, Exception> done, float delay)
        {
            var deadline = Time.realtimeSinceStartup + delay;
            while (Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D frame = null;
            Exception error = null;
            try
            {
                if (!allowed()) throw new OperationCanceledException("Run stopped or paused.");
                frame = ScreenCapture.CaptureScreenshotAsTexture();
                if (frame == null) throw new InvalidOperationException("Game frame unavailable.");
            }
            catch (Exception ex) { error = ex; }
            done(frame, error);
        }

        public void Pointer(string operation, Vector2 from, Vector2 to, float duration,
            Func<bool> allowed, Action<string, Exception> done, string targetName = null, float delay = 0, Func<Vector2?> locateTarget = null)
        {
            StartCoroutine(PointerSequence(operation, from, to, duration, allowed, done, targetName, delay, locateTarget));
        }

        private IEnumerator PointerSequence(string operation, Vector2 from, Vector2 to, float duration,
            Func<bool> allowed, Action<string, Exception> done, string expectedTarget, float delay, Func<Vector2?> locateTarget)
        {
            var readyAt = Time.realtimeSinceStartup + delay;
            while (Time.realtimeSinceStartup < readyAt)
            {
                if (!allowed()) { done(null, new OperationCanceledException("Run stopped or paused before input.")); yield break; }
                yield return new WaitForSecondsRealtime(0.1f);
            }
            if (locateTarget != null)
            {
                var readyDeadline = Time.realtimeSinceStartup + 25;
                var found = false;
                while (Time.realtimeSinceStartup < readyDeadline)
                {
                    if (!allowed()) { done(null, new OperationCanceledException("Run stopped before target readiness.")); yield break; }
                    Vector2? location = null;
                    Exception lookupError = null;
                    try { location = locateTarget(); } catch (Exception ex) { lookupError = ex; }
                    if (lookupError != null) { done(null, lookupError); yield break; }
                    if (location.HasValue) { from = to = location.Value; found = true; break; }
                    yield return new WaitForSecondsRealtime(0.1f);
                }
                if (!found) { done(null, new TimeoutException("Planned UI object was not the raycast-ready target within 25 seconds; no input dispatched.")); yield break; }
            }
            PointerEventData pointer = null;
            GameObject press = null, drag = null;
            Exception failure = null;
            var targetName = "";
            var started = Time.realtimeSinceStartup;
            var dragging = false;
            try
            {
                if (!allowed()) throw new OperationCanceledException("Run stopped or paused.");
                var system = EventSystem.current;
                if (system == null || !system.isActiveAndEnabled) throw new InvalidOperationException("No active EventSystem.");
                pointer = new PointerEventData(system) { pointerId = -731, button = PointerEventData.InputButton.Left,
                    position = from, pressPosition = from, eligibleForClick = true, clickCount = 1, clickTime = Time.unscaledTime,
                    useDragThreshold = false };
                var hit = Raycast(system, pointer);
                if (hit.gameObject == null) throw new InvalidOperationException("No raycast target at the requested screen point.");
                pointer.pointerCurrentRaycast = hit; pointer.pointerPressRaycast = hit;
                var target = hit.gameObject;
                targetName = target.name;
                var targetHandler = ExecuteEvents.GetEventHandler<IPointerDownHandler>(target) ??
                    ExecuteEvents.GetEventHandler<IPointerClickHandler>(target) ?? ExecuteEvents.GetEventHandler<IDragHandler>(target);
                if (string.IsNullOrWhiteSpace(expectedTarget) || targetHandler == null || targetHandler.name != expectedTarget)
                    throw new InvalidOperationException("Raycast handler mismatch: expected " + expectedTarget + ", actual " + (targetHandler == null ? "<none>" : targetHandler.name) + ", hit " + targetName + "; no input dispatched.");
                if (operation == "ui_drag")
                {
                    drag = ExecuteEvents.GetEventHandler<IDragHandler>(target);
                    if (drag == null) throw new InvalidOperationException("Target has no EventSystem drag handler; custom gameplay input is unsupported.");
                }
                else if (ExecuteEvents.GetEventHandler<IPointerClickHandler>(target) == null &&
                    ExecuteEvents.GetEventHandler<IPointerDownHandler>(target) == null)
                    throw new InvalidOperationException("Target has no EventSystem pointer handler; custom gameplay input is unsupported.");
                press = ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerDownHandler);
                if (press == null) press = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
                pointer.pointerPress = press; pointer.rawPointerPress = target;
                pointer.pointerDrag = drag;
                activePointer = pointer; activePress = press; activeDrag = drag;
                if (drag != null)
                {
                    ExecuteEvents.Execute(drag, pointer, ExecuteEvents.initializePotentialDrag);
                    ExecuteEvents.Execute(drag, pointer, ExecuteEvents.beginDragHandler);
                    pointer.dragging = dragging = true;
                    pointer.eligibleForClick = false;
                }
            }
            catch (Exception ex) { failure = ex; }

            while (failure == null && Time.realtimeSinceStartup - started < duration)
            {
                yield return null;
                try
                {
                    if (!allowed()) throw new OperationCanceledException("Run stopped or paused; pointer released without click/drop.");
                    if (operation == "ui_drag")
                    {
                        if (drag == null || !drag.activeInHierarchy) throw new InvalidOperationException("Drag target disappeared.");
                        var position = Vector2.Lerp(from, to, Mathf.Clamp01((Time.realtimeSinceStartup - started) / duration));
                        pointer.delta = position - pointer.position; pointer.position = position;
                        pointer.pointerCurrentRaycast = Raycast(EventSystem.current, pointer);
                        ExecuteEvents.Execute(drag, pointer, ExecuteEvents.dragHandler);
                    }
                }
                catch (Exception ex) { failure = ex; }
            }

            try
            {
                if (pointer != null)
                {
                    pointer.eligibleForClick &= failure == null;
                    if (press != null) ExecuteEvents.Execute(press, pointer, ExecuteEvents.pointerUpHandler);
                    if (failure == null)
                    {
                        var hit = Raycast(EventSystem.current, pointer);
                        if (dragging)
                        {
                            if (hit.gameObject != null) ExecuteEvents.ExecuteHierarchy(hit.gameObject, pointer, ExecuteEvents.dropHandler);
                        }
                        else if (pointer.eligibleForClick && press != null &&
                            ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject) == press)
                            ExecuteEvents.Execute(press, pointer, ExecuteEvents.pointerClickHandler);
                    }
                    if (dragging && drag != null) ExecuteEvents.Execute(drag, pointer, ExecuteEvents.endDragHandler);
                }
            }
            catch (Exception ex) { failure = failure ?? ex; }
            activePointer = null; activePress = activeDrag = null;
            done("EventSystem pointer sequence dispatched to " + targetName + "; observe game state to determine the outcome.", failure);
        }

        private static RaycastResult Raycast(EventSystem system, PointerEventData pointer)
        {
            if (system == null) throw new InvalidOperationException("EventSystem disappeared.");
            var hits = new List<RaycastResult>();
            system.RaycastAll(pointer, hits);
            foreach (var hit in hits) if (hit.gameObject != null) return hit;
            return new RaycastResult();
        }
    }
}
