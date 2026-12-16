using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Tutorial;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Tutorial.Tests
{
    public sealed class TutorialShapeMaskTests
    {
        private readonly List<Object> _created = new List<Object>();
        private TutorialShapeMask _mask;

        [TearDown]
        public void TearDown()
        {
            _mask?.Dispose();
            foreach (Object created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void Draw_LightsTheSpriteSilhouetteWhereTheCameraSeesIt()
        {
            Camera camera = CreateCamera();
            SpriteRenderer sprite = CreateDisc(new Vector3(-3f, 2f, 0f));
            _mask = new TutorialShapeMask(Shader.Find("Hidden/UnityArchitect/Tutorial/ShapeMask"));

            Assert.That(_mask.Draw(camera, new Renderer[] { sprite }), Is.True);

            Texture2D pixels = Read(_mask.Texture);
            Assert.That(AlphaAt(pixels, camera, new Vector3(-3f, 2f, 0f)), Is.GreaterThan(0.9f), "centre");
            Assert.That(AlphaAt(pixels, camera, new Vector3(3f, 2f, 0f)), Is.LessThan(0.1f), "mirrored x");
            Assert.That(AlphaAt(pixels, camera, new Vector3(-3f, -2f, 0f)), Is.LessThan(0.1f), "mirrored y");
            Assert.That(AlphaAt(pixels, camera, new Vector3(-3.45f, 2.45f, 0f)), Is.LessThan(0.1f), "disc corner");
        }

        [Test]
        public void Shade_IsClearOnTheShapeAndDarkAwayFromIt()
        {
            Camera camera = CreateCamera();
            SpriteRenderer sprite = CreateDisc(new Vector3(-3f, 2f, 0f));
            _mask = new TutorialShapeMask(Shader.Find("Hidden/UnityArchitect/Tutorial/ShapeMask"));
            _mask.Draw(camera, new Renderer[] { sprite });
            var shade = new Material(Shader.Find("Hidden/UnityArchitect/Tutorial/ShapeShade"))
            {
                color = new Color(0f, 0f, 0f, 0.7f)
            };
            _created.Add(shade);
            var output = new RenderTexture(_mask.Texture.width, _mask.Texture.height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            _created.Add(output);

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = output;
            GL.Clear(false, true, Color.white);
            RenderTexture.active = previous;

            // Blended over a white scene: the shape stays white, the rest darkens by the shade's alpha.
            Graphics.Blit(_mask.Texture, output, shade);

            Texture2D pixels = Read(output);
            Assert.That(PixelAt(pixels, camera, new Vector3(-3f, 2f, 0f)).r, Is.GreaterThan(0.95f), "on the shape");
            Assert.That(PixelAt(pixels, camera, new Vector3(3f, -2f, 0f)).r, Is.EqualTo(0.3f).Within(0.02f), "away");
        }

        [Test]
        public void Draw_WithoutVisibleRenderers_ReturnsFalse()
        {
            Camera camera = CreateCamera();
            SpriteRenderer sprite = CreateDisc(Vector3.zero);
            sprite.enabled = false;
            _mask = new TutorialShapeMask(Shader.Find("Hidden/UnityArchitect/Tutorial/ShapeMask"));

            Assert.That(_mask.Draw(camera, new Renderer[] { sprite }), Is.False);
            Assert.That(_mask.Draw(camera, new Renderer[0]), Is.False);
        }

        private Camera CreateCamera()
        {
            var target = new RenderTexture(400, 200, 0);
            _created.Add(target);
            var host = new GameObject("Shape Mask Camera");
            _created.Add(host);
            Camera camera = host.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.targetTexture = target;
            camera.enabled = false;
            return camera;
        }

        private SpriteRenderer CreateDisc(Vector3 position)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _created.Add(texture);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - size / 2f;
                    float dy = y + 0.5f - size / 2f;
                    float alpha = dx * dx + dy * dy <= size * size / 4f ? 1f : 0f;
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            _created.Add(sprite);
            var host = new GameObject("Disc");
            _created.Add(host);
            host.transform.position = position;
            SpriteRenderer renderer = host.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            return renderer;
        }

        private Texture2D Read(RenderTexture texture)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = texture;
            var pixels = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            _created.Add(pixels);
            pixels.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            pixels.Apply();
            RenderTexture.active = previous;
            return pixels;
        }

        private static float AlphaAt(Texture2D pixels, Camera camera, Vector3 world)
        {
            return PixelAt(pixels, camera, world).a;
        }

        private static Color PixelAt(Texture2D pixels, Camera camera, Vector3 world)
        {
            Vector3 screen = camera.WorldToScreenPoint(world);
            return pixels.GetPixel((int)(screen.x / TutorialShapeMask.Downscale),
                (int)(screen.y / TutorialShapeMask.Downscale));
        }
    }
}
