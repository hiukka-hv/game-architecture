using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor
{
    internal static class UGuiPrefabRenderer
    {
        private static readonly Color Background = new Color(0.5f, 0.5f, 0.5f, 1f);

        public static Texture2D Render(GameObject prefab, UGuiRenderSize size, Vector2 reference,
            IReadOnlyList<string> activate, IReadOnlyList<string> deactivate, bool fill)
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            RenderTexture target = null;
            RenderTexture previous = RenderTexture.active;
            try
            {
                float scale = Mathf.Min(size.Width / reference.x, size.Height / reference.y);
                Vector2 canvasSize = new Vector2(size.Width / scale, size.Height / scale);
                Camera camera = CreateCamera(scene, canvasSize);
                RectTransform canvas = CreateCanvas(scene, camera, canvasSize);
                GameObject instance = Instantiate(prefab, scene);
                instance.transform.SetParent(canvas, false);
                if (fill)
                {
                    Stretch((RectTransform)instance.transform);
                }

                SetActive(instance.transform, activate, true);
                SetActive(instance.transform, deactivate, false);
                ApplySafeArea(instance, size);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)instance.transform);
                Canvas.ForceUpdateCanvases();

                target = RenderTexture.GetTemporary(
                    size.Width, size.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                var texture = new Texture2D(size.Width, size.Height, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, size.Width, size.Height), 0, 0);
                texture.Apply();
                return texture;
            }
            finally
            {
                RenderTexture.active = previous;
                if (target != null)
                {
                    RenderTexture.ReleaseTemporary(target);
                }

                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static GameObject Instantiate(GameObject source, Scene scene)
        {
            if (PrefabUtility.IsPartOfPrefabAsset(source))
            {
                return (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
            }

            GameObject copy = UnityEngine.Object.Instantiate(source);
            copy.name = source.name;
            SceneManager.MoveGameObjectToScene(copy, scene);
            return copy;
        }

        private static Camera CreateCamera(Scene scene, Vector2 canvasSize)
        {
            var cameraObject = new GameObject("RenderCamera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene;
            camera.orthographic = true;
            camera.orthographicSize = canvasSize.y / 2f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 1000f;
            camera.transform.position = new Vector3(0f, 0f, -100f);
            return camera;
        }

        private static RectTransform CreateCanvas(Scene scene, Camera camera, Vector2 canvasSize)
        {
            var canvasObject = new GameObject("RenderCanvas", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(canvasObject, scene);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            var rect = (RectTransform)canvasObject.transform;
            rect.sizeDelta = canvasSize;
            rect.position = Vector3.zero;
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.localPosition = Vector3.zero;
        }

        private static void SetActive(Transform root, IReadOnlyList<string> paths, bool active)
        {
            foreach (string path in paths)
            {
                Transform child = root.Find(path);
                if (child == null)
                {
                    throw new ArgumentException(
                        $"'{root.name}' has no child '{path}' to {(active ? "activate" : "deactivate")}.");
                }

                child.gameObject.SetActive(active);
            }
        }

        private static void ApplySafeArea(GameObject instance, UGuiRenderSize size)
        {
            Rect safeArea = Rect.MinMaxRect(
                size.SafeLeft, size.SafeBottom, size.Width - size.SafeRight, size.Height - size.SafeTop);
            var screen = new Vector2(size.Width, size.Height);
            foreach (UGuiSafeAreaFitter fitter in instance.GetComponentsInChildren<UGuiSafeAreaFitter>(true))
            {
                fitter.Apply(safeArea, screen);
            }
        }
    }
}
