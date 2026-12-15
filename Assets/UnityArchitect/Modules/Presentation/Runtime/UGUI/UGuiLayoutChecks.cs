using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// Checks a UI prefab against the layout rules a mockup build follows, for a game's content tests: art is not
    /// stretched, art set by code sits in an <see cref="UGuiImageSlot"/>, and text has a
    /// <see cref="UGuiTextStyleBinding"/>. Each check returns the hierarchy paths that break it. Stateless.
    /// </summary>
    public static class UGuiLayoutChecks
    {
        /// <returns>Simple or filled images whose rect does not have their sprite's proportions.</returns>
        public static IReadOnlyList<string> StretchedImages(GameObject root, float tolerance = 0.03f)
        {
            var found = new List<string>();
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.sprite == null || image.preserveAspect
                    || image.type == Image.Type.Sliced || image.type == Image.Type.Tiled)
                {
                    continue;
                }

                Rect rect = ((RectTransform)image.transform).rect;
                Vector2 art = image.sprite.rect.size;
                if (rect.width <= 0f || rect.height <= 0f || art.y <= 0f)
                {
                    continue;
                }

                float ratio = rect.width / rect.height / (art.x / art.y);
                if (Mathf.Abs(ratio - 1f) > tolerance)
                {
                    found.Add(PathOf(image.transform, root.transform));
                }
            }

            return found;
        }

        /// <returns>The given images that have no <see cref="UGuiImageSlot"/> or no demo sprite.</returns>
        public static IReadOnlyList<string> SlotsWithoutDemo(GameObject root, IEnumerable<Image> setByCode)
        {
            var found = new List<string>();
            foreach (Image image in setByCode)
            {
                if (image == null)
                {
                    continue;
                }

                if (image.GetComponent<UGuiImageSlot>() == null || image.sprite == null)
                {
                    found.Add(PathOf(image.transform, root.transform));
                }
            }

            return found;
        }

        /// <returns>Texts without a <see cref="UGuiTextStyleBinding"/>.</returns>
        public static IReadOnlyList<string> UnstyledTexts(GameObject root)
        {
            var found = new List<string>();
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.GetComponent<UGuiTextStyleBinding>() == null)
                {
                    found.Add(PathOf(text.transform, root.transform));
                }
            }

            return found;
        }

        private static string PathOf(Transform transform, Transform root)
        {
            string path = transform.name;
            for (Transform parent = transform.parent; parent != null && parent != root.parent; parent = parent.parent)
            {
                path = parent.name + "/" + path;
            }

            return path;
        }
    }
}
