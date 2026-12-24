// asoyon by y0f (jonathan)
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Asoyon.Editor
{
    // Panels, shortcuts, overlays and the theme.
    public static class AsoBakeInterface
    {
        // The radius of a sliced sprite whose multiplier is 1.
        private const float SpriteRadius = 32f;

        public static void Bake(AsoPlayerParts parts, AsoSceneLinks.Links links, bool mobile)
        {
            AsoConfig config = parts.Config;
            Color[] palette = AsoPalette.Derive(config.theme.accent, config.theme.background, config.theme.text);
            foreach (AsoUI panel in links.Panels)
            {
                panel.palette = palette.ToArray();
                panel.desktopRoot = Root(panel, "Desktop", panel.desktopRoot);
                panel.vrRoot = Root(panel, "VR", panel.vrRoot);
                panel.mobileRoot = Root(panel, "Mobile", panel.mobileRoot);
                if (mobile && panel.desktopRoot != null) panel.desktopRoot.SetActive(false);
            }
            // A panel inside another one is painted with it: a second coat would take a new colour for a default.
            List<Transform> roots = links.Panels.Select(panel => panel.transform).Append(parts.Diagnostics.transform).Distinct().ToList();
            foreach (Transform root in roots.Where(root => !roots.Any(other => other != root && root.IsChildOf(other)))) Paint(root, palette, config.theme.cornerStyle);
            parts.Diagnostics.textTag = Tag(palette[AsoUI.PAL_TEXT]);
            parts.Diagnostics.warnTag = Tag(palette[AsoUI.PAL_WARN]);
            parts.Diagnostics.accentTag = Tag(palette[AsoUI.PAL_ACCENT]);

            AsoUI remote = links.Panels.FirstOrDefault(panel => panel.handheld);
            foreach (AsoUI panel in links.Panels) panel.remote = panel.handheld ? null : remote;

            // Every copy of the controls brings the keys, and two answers to one press cancel each other.
            // The bake may remove no behaviour, so the other copies get no key.
            foreach (AsoShortcuts copy in links.Shortcuts.Skip(1))
            {
                copy.fullscreenKey = copy.resyncKey = copy.subtitlesKey = copy.volumeDownKey = copy.volumeUpKey = copy.muteKey = KeyCode.None;
            }
            foreach (AsoShortcuts shortcuts in links.Shortcuts)
            {
                shortcuts.radius = config.shortcutRadius;
                shortcuts.panels = links.Panels.ToArray();
                shortcuts.screens = parts.Player.screenAnchors.ToArray();
            }
            foreach (AsoOverlay overlay in links.Overlays)
            {
                overlay.radius = config.shortcutRadius;
                overlay.screens = parts.Player.screenAnchors.ToArray();
            }
        }

        private static GameObject Root(AsoUI panel, string name, GameObject own)
        {
            Transform child = panel.transform.Find(name);
            return child != null ? child.gameObject : own;
        }

        private static float Corner(AsoCornerStyle style)
        {
            if (style == AsoCornerStyle.Square) return 4f;
            return style == AsoCornerStyle.Round ? 0.6f : 1f;
        }

        private static string Tag(Color color)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGB(color).ToLowerInvariant() + ">";
        }

        // The prefab has the default colours; every graphic and tint with one of them gets the colour of the palette.
        public static void Paint(Transform root, Color[] palette, AsoCornerStyle corners)
        {
            bool dark = AsoPalette.IsDark(palette[AsoUI.PAL_PANEL]);
            float corner = Corner(corners);
            Color[] defaults = AsoPalette.Default();
            Graphic[] graphics = root.GetComponentsInChildren<Graphic>(true);
            // Read before anything is painted: the token of a graphic depends on the default colour of what lies behind it.
            int[] tokens = graphics.Select(graphic => Token(defaults, graphic, dark)).ToArray();
            for (int i = 0; i < graphics.Length; i++)
            {
                if (tokens[i] >= 0) graphics[i].color = Keep(palette[tokens[i]], graphics[i].color.a);
            }

            foreach (Selectable selectable in root.GetComponentsInChildren<Selectable>(true))
            {
                ColorBlock colors = selectable.colors;
                colors.normalColor = Swap(defaults, palette, colors.normalColor);
                colors.highlightedColor = Swap(defaults, palette, colors.highlightedColor);
                colors.pressedColor = Swap(defaults, palette, colors.pressedColor);
                colors.selectedColor = Swap(defaults, palette, colors.selectedColor);
                colors.disabledColor = Swap(defaults, palette, colors.disabledColor);
                selectable.colors = colors;
            }

            foreach (InputField field in root.GetComponentsInChildren<InputField>(true))
            {
                if (field.customCaretColor) field.caretColor = Swap(defaults, palette, field.caretColor);
                field.selectionColor = Swap(defaults, palette, field.selectionColor);
            }

            if (corner == 1f) return;
            foreach (Image image in graphics.OfType<Image>())
            {
                if (image.type == Image.Type.Sliced && image.sprite != null && !IsPill(image)) image.pixelsPerUnitMultiplier *= corner;
            }
        }

        // The second line of the playing row and the accent have one default colour, so what lies behind tells them apart.
        // In a light theme the pale add button is too light for the ink.
        private static int Token(Color[] defaults, Graphic graphic, bool dark)
        {
            int token = Exact(defaults, graphic.color);
            if (!dark && token == AsoUI.PAL_INK && TokenBehind(defaults, graphic) == AsoUI.PAL_PALE) return AsoUI.PAL_TEXT;
            if (token != AsoUI.PAL_ACCENT || !(graphic is TMPro.TMP_Text)) return token;
            return TokenBehind(defaults, graphic) == AsoUI.PAL_NOW ? AsoUI.PAL_NOWTEXT : token;
        }

        private static int TokenBehind(Color[] defaults, Graphic graphic)
        {
            for (Transform at = graphic.transform.parent; at != null; at = at.parent)
            {
                Graphic behind = at.GetComponent<Graphic>();
                int token = behind != null && behind.color.a > 0.5f ? Exact(defaults, behind.color) : -1;
                if (token >= 0) return token;
            }
            return -1;
        }

        private static int Exact(Color[] defaults, Color color)
        {
            for (int i = 0; i < defaults.Length; i++)
            {
                if (AsoPalette.Same(defaults[i], color)) return i;
            }
            return -1;
        }

        private static Color Swap(Color[] defaults, Color[] palette, Color color)
        {
            int token = Exact(defaults, color);
            return token < 0 ? color : Keep(palette[token], color.a);
        }

        private static Color Keep(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        // Bars, switches and slider heads are rounded to half their height and keep that shape in every corner style.
        private static bool IsPill(Image image)
        {
            Rect rect = image.rectTransform.rect;
            float radius = SpriteRadius / Mathf.Max(image.pixelsPerUnitMultiplier, 0.01f);
            return radius * 2f >= Mathf.Min(rect.width, rect.height) - 0.5f;
        }
    }
}
