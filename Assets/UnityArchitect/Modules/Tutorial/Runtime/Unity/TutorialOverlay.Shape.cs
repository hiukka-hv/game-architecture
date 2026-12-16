using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.Tutorial
{
    // Shape highlight: the shade is one full-screen image whose hole is the target's outline, drawn each frame by
    // TutorialShapeMask from the renderers a highlight source lists. Without the prefab parts or any renderer the
    // overlay keeps the rectangle shade.
    public sealed partial class TutorialOverlay
    {
        private static readonly int SpreadId = Shader.PropertyToID("_Spread");
        private static readonly int SoftnessId = Shader.PropertyToID("_Softness");

        [Header("Shape highlight")]
        [Tooltip("Full-screen image for Shape styles; stretch it over the whole screen, not the safe area.")]
        [SerializeField] private RawImage shapeShade;
        [SerializeField] private Shader shapeMaskShader;
        [SerializeField] private Shader shapeShadeShader;

        private readonly List<Renderer> _shapeRenderers = new List<Renderer>();
        private TutorialShapeMask _shapeMask;
        private Material _shapeMaterial;

        // Lights the target's outline when the style asks and the target lists renderers; false keeps the rectangle.
        private bool LayoutShapeShade()
        {
            bool shown = _style.highlight == TutorialHighlight.Shape && _style.shade > 0f && DrawShape();
            if (shapeShade != null)
            {
                shapeShade.enabled = shown;
            }

            if (!shown)
            {
                return false;
            }

            for (int i = 0; i < shade.Length; i++)
            {
                shade[i].enabled = false;
            }

            Color color = _shapeMaterial.color;
            color.a = _style.shade;
            _shapeMaterial.color = color;
            _shapeMaterial.SetFloat(SpreadId, _style.shapeSpread / TutorialShapeMask.Downscale);
            _shapeMaterial.SetFloat(SoftnessId, _style.shapeSoftness);
            shapeShade.texture = _shapeMask.Texture;
            shapeShade.uvRect = ShadeUv(Camera.main);
            return true;
        }

        // The mask covers the camera's view; the image may not (safe area, scaler), so it samples only its own part.
        private Rect ShadeUv(Camera camera)
        {
            var corners = new Vector3[4];
            shapeShade.rectTransform.GetWorldCorners(corners);
            Camera canvasCamera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _canvas.worldCamera : null;
            Vector2 min = RectTransformUtility.WorldToScreenPoint(canvasCamera, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(canvasCamera, corners[2]);
            Rect view = camera.pixelRect;
            return Rect.MinMaxRect((min.x - view.xMin) / view.width, (min.y - view.yMin) / view.height,
                (max.x - view.xMin) / view.width, (max.y - view.yMin) / view.height);
        }

        private bool DrawShape()
        {
            if (shapeShade == null || shapeMaskShader == null || shapeShadeShader == null || !CollectRenderers())
            {
                return false;
            }

            _shapeMask ??= new TutorialShapeMask(shapeMaskShader);
            if (_shapeMaterial == null)
            {
                _shapeMaterial = new Material(shapeShadeShader) { hideFlags = HideFlags.HideAndDontSave };
                shapeShade.material = _shapeMaterial;
            }

            return _shapeMask.Draw(Camera.main, _shapeRenderers);
        }

        private bool CollectRenderers()
        {
            _shapeRenderers.Clear();
            if (_step == null || !_step.HasTarget)
            {
                return false;
            }

            foreach (ITutorialTargetResolver resolver in _resolvers)
            {
                if (resolver is ITutorialHighlightSource source &&
                    source.TryGetRenderers(_step.TargetId, _shapeRenderers))
                {
                    return _shapeRenderers.Count > 0;
                }
            }

            TutorialTarget target = TutorialTarget.Find(_step.TargetId);
            target?.GetRenderers(_shapeRenderers);
            return _shapeRenderers.Count > 0;
        }

        private void HideShapeShade()
        {
            if (shapeShade != null)
            {
                shapeShade.enabled = false;
            }

            _shapeRenderers.Clear();
        }

        private void ReleaseShape()
        {
            _shapeMask?.Dispose();
            _shapeMask = null;
            if (_shapeMaterial != null)
            {
                Destroy(_shapeMaterial);
                _shapeMaterial = null;
            }
        }
    }
}
