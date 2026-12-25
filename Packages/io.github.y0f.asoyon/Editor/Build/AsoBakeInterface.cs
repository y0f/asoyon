// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Asoyon.Editor
{
    public static class AsoBakeInterface
    {
        // Corner radius of a sliced sprite at pixelsPerUnitMultiplier 1.
        private const float SpriteRadius = 32f;

        public static void Bake(AsoPlayerParts parts, AsoSceneLinks.Links links, bool mobile)
        {
            AsoConfig config = parts.Config;
            Color[] palette = AsoPalette.Derive(config.theme);
            Color[] choices = AsoPalette.Choices(palette);
            foreach (AsoUI panel in links.Panels)
            {
                panel._Paint(palette);
                panel.palettes = choices;
                panel.desktopRoot = Root(panel, "Desktop", panel.desktopRoot);
                panel.vrRoot = Root(panel, "VR", panel.vrRoot);
                panel.mobileRoot = Root(panel, "Mobile", panel.mobileRoot);
                if (mobile && panel.desktopRoot != null) panel.desktopRoot.SetActive(false);
                if (panel.currentLinkRow != null) panel.currentLinkRow.SetActive(config.showLink);
            }
            parts.Diagnostics._Paint(palette);
            parts.Diagnostics.palettes = choices;
            // A nested panel gets its corners only once, with its parent.
            List<Transform> roots = links.Panels.Select(panel => panel.transform).Append(parts.Diagnostics.transform).Distinct().ToList();
            foreach (Transform root in roots.Where(root => !roots.Any(other => other != root && root.IsChildOf(other)))) Corners(root, config.theme.cornerStyle);

            AsoUI remote = links.Panels.FirstOrDefault(panel => panel.handheld);
            foreach (AsoUI panel in links.Panels) panel.remote = panel.handheld ? null : remote;

            // Two copies of the shortcuts would cancel each other's key presses, so only the first keeps its keys.
            // The bake must not remove an UdonBehaviour (ASO0016).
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
            string exitKeys = ExitKeys(links.Shortcuts.FirstOrDefault());
            foreach (AsoOverlay overlay in links.Overlays)
            {
                overlay.exitKeys = exitKeys;
                overlay.radius = config.shortcutRadius;
                overlay.screens = parts.Player.screenAnchors.ToArray();
            }
        }

        private static string ExitKeys(AsoShortcuts shortcuts)
        {
            return shortcuts == null || shortcuts.fullscreenKey == KeyCode.None ? "Esc" : shortcuts.fullscreenKey + " / Esc";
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

        public static void Corners(Transform root, AsoCornerStyle style)
        {
            float corner = Corner(style);
            if (corner == 1f) return;
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.type == Image.Type.Sliced && image.sprite != null && !IsPill(image)) image.pixelsPerUnitMultiplier *= corner;
            }
        }

        // Fully rounded bars, switches and slider heads keep their shape in every corner style.
        private static bool IsPill(Image image)
        {
            Rect rect = image.rectTransform.rect;
            float radius = SpriteRadius / Mathf.Max(image.pixelsPerUnitMultiplier, 0.01f);
            return radius * 2f >= Mathf.Min(rect.width, rect.height) - 0.5f;
        }
    }
}
