using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityArchitect.Platforms.Unity.Tutorial
{
    /// <summary>
    /// Draws the silhouettes of a step's target renderers, as the camera sees them, into a small screen-sized texture
    /// that the Shape shade cuts its hole from. Owns the texture, material and command buffer until disposed; draws
    /// immediately on the main thread and never changes the renderers themselves.
    /// </summary>
    public sealed class TutorialShapeMask : IDisposable
    {
        public const int Downscale = 2;

        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private readonly Material _material;
        private readonly Dictionary<Texture, Material> _textured = new Dictionary<Texture, Material>();
        private readonly List<Material> _parts = new List<Material>();
        private readonly CommandBuffer _buffer = new CommandBuffer { name = "Tutorial Shape Mask" };
        private RenderTexture _texture;

        public TutorialShapeMask(Shader maskShader)
        {
            if (maskShader == null)
            {
                throw new ArgumentNullException(nameof(maskShader));
            }

            _material = new Material(maskShader) { hideFlags = HideFlags.HideAndDontSave };
        }

        public RenderTexture Texture => _texture;

        /// <summary>Redraws the mask for these renderers.</summary>
        /// <returns>False when nothing visible was drawn, so the caller falls back to the rectangle.</returns>
        public bool Draw(Camera camera, IReadOnlyList<Renderer> renderers)
        {
            if (camera == null || renderers == null || renderers.Count == 0)
            {
                return false;
            }

            EnsureTexture(camera.pixelWidth, camera.pixelHeight);
            _buffer.Clear();
            _buffer.SetRenderTarget(_texture);
            _buffer.ClearRenderTarget(false, true, Color.clear);
            // The command buffer adjusts the projection for the graphics API and the render texture itself.
            _buffer.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
            bool drew = false;
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                renderer.GetSharedMaterials(_parts);
                int parts = Mathf.Max(1, _parts.Count);
                for (int part = 0; part < parts; part++)
                {
                    Material source = part < _parts.Count ? _parts[part] : null;
                    _buffer.DrawRenderer(renderer, MaskFor(renderer, source), part);
                }

                drew = true;
            }

            if (drew)
            {
                Graphics.ExecuteCommandBuffer(_buffer);
            }

            return drew;
        }

        public void Dispose()
        {
            _buffer.Release();
            Destroy(_material);
            foreach (Material material in _textured.Values)
            {
                Destroy(material);
            }

            _textured.Clear();
            ReleaseTexture();
        }

        // A sprite brings its texture itself; a mesh, such as a Spine skeleton, keeps it in its material, so without
        // this its silhouette would be its whole quads.
        private Material MaskFor(Renderer renderer, Material source)
        {
            Texture texture = renderer is SpriteRenderer || source == null || !source.HasProperty(MainTexId)
                ? null : source.GetTexture(MainTexId);
            if (texture == null)
            {
                return _material;
            }

            if (!_textured.TryGetValue(texture, out Material material))
            {
                material = new Material(_material) { hideFlags = HideFlags.HideAndDontSave };
                material.SetTexture(MainTexId, texture);
                _textured.Add(texture, material);
            }

            return material;
        }

        private void EnsureTexture(int screenWidth, int screenHeight)
        {
            int width = Mathf.Max(1, screenWidth / Downscale);
            int height = Mathf.Max(1, screenHeight / Downscale);
            if (_texture != null && _texture.width == width && _texture.height == height)
            {
                return;
            }

            ReleaseTexture();
            _texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = "Tutorial Shape Mask",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _texture.Create();
        }

        private void ReleaseTexture()
        {
            if (_texture == null)
            {
                return;
            }

            _texture.Release();
            Destroy(_texture);
            _texture = null;
        }

        private static void Destroy(UnityEngine.Object target)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(target);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }
}
