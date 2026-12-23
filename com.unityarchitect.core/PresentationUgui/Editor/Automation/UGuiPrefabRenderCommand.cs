using System;
using System.Collections.Generic;
using System.IO;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor
{
    internal sealed class UGuiPrefabRenderCommand : IUnityAutomationCommand
    {
        private const string OutputRoot = "Library/UnityArchitect/Automation/Renders";

        public string Name => "prefab.render";

        public UnityAutomationCommandResult Execute(string argumentsJson)
        {
            Arguments arguments = JsonUtility.FromJson<Arguments>(argumentsJson);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(arguments.prefab);
            if (prefab == null)
            {
                return UnityAutomationCommandResult.Fail($"No prefab at '{arguments.prefab}'.");
            }

            UGuiRenderSize[] sizes = arguments.sizes is { Length: > 0 } ? arguments.sizes : DefaultSizes();
            foreach (UGuiRenderSize size in sizes)
            {
                string problem = size.Validate();
                if (problem != null)
                {
                    return UnityAutomationCommandResult.Fail(problem);
                }
            }

            Texture2D mockup = LoadMockup(arguments.mockup);
            string folder = Path.Combine(OutputRoot, prefab.name).Replace('\\', '/');
            Directory.CreateDirectory(folder);
            var output = new Output { prefab = arguments.prefab };
            var reference = new Vector2(
                arguments.referenceWidth > 0 ? arguments.referenceWidth : 1080f,
                arguments.referenceHeight > 0 ? arguments.referenceHeight : 1920f);
            try
            {
                foreach (UGuiRenderSize size in sizes)
                {
                    output.files.Add(RenderOne(prefab, size, reference, arguments, folder, mockup));
                }
            }
            finally
            {
                if (mockup != null)
                {
                    UnityEngine.Object.DestroyImmediate(mockup);
                }
            }

            return UnityAutomationCommandResult.Pass(
                $"Rendered {output.files.Count} sizes of '{prefab.name}'; compare each with the mockup (F40).",
                JsonUtility.ToJson(output));
        }

        private static RenderedFile RenderOne(GameObject prefab, UGuiRenderSize size, Vector2 reference,
            Arguments arguments, string folder, Texture2D mockup)
        {
            Texture2D texture = UGuiPrefabRenderer.Render(
                prefab, size, reference, arguments.activate ?? Array.Empty<string>(),
                arguments.deactivate ?? Array.Empty<string>(), !arguments.keepSize);
            try
            {
                var file = new RenderedFile
                {
                    label = size.Label, width = size.Width, height = size.Height,
                    path = $"{folder}/{size.Label}.png"
                };
                File.WriteAllBytes(file.path, texture.EncodeToPNG());
                if (mockup != null && mockup.width == size.Width && mockup.height == size.Height)
                {
                    file.overlay = $"{folder}/{size.Label}Overlay.png";
                    File.WriteAllBytes(file.overlay, Blend(texture, mockup).EncodeToPNG());
                }

                return file;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static Texture2D Blend(Texture2D render, Texture2D mockup)
        {
            Color[] a = render.GetPixels();
            Color[] b = mockup.GetPixels();
            for (int index = 0; index < a.Length; index++)
            {
                a[index] = Color.Lerp(a[index], b[index], 0.5f);
            }

            render.SetPixels(a);
            render.Apply();
            return render;
        }

        private static Texture2D LoadMockup(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"No mockup at '{path}'.", path);
            }

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(File.ReadAllBytes(path));
            return texture;
        }

        private static UGuiRenderSize[] DefaultSizes() => new[]
        {
            new UGuiRenderSize("Mockup", 1080, 1920),
            new UGuiRenderSize("TallNotch", 1080, 2340, 60, 100),
            new UGuiRenderSize("Tablet", 1536, 2048)
        };

        [Serializable]
        private sealed class Arguments
        {
            public string prefab;
            public UGuiRenderSize[] sizes;
            public string[] activate;
            public string[] deactivate;
            public string mockup;
            public bool keepSize;
            public int referenceWidth;
            public int referenceHeight;
        }

        [Serializable]
        private sealed class Output
        {
            public string prefab;
            public List<RenderedFile> files = new List<RenderedFile>();
        }

        [Serializable]
        private sealed class RenderedFile
        {
            public string label;
            public int width;
            public int height;
            public string path;
            public string overlay;
        }
    }
}
