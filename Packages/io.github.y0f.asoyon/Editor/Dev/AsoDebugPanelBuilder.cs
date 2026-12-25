// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.IO;
using System.Linq;
using TMPro;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.Udon;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Parts/Debug Panel holds only the view: Wire connects it to the AsoDiagnostics of its player.
    public static class AsoDebugPanelBuilder
    {
        public const string PartPath = AsoAssets.Pkg + "/Runtime/Prefabs/Parts/Debug Panel.prefab";

        // The corners of the shapes in the sheet are 32 units wide.
        private const float SpriteRadius = 32f;
        private const float RowSize = 16f;
        private const float RowPitch = 26f;
        private const float NoteSize = 17f;
        private const float LogPitch = 28f;
        // The design comes from a browser, which rounds the baseline of this size up to a pixel.
        private const float NoteRise = 1.5f;
        private const float HeaderHeight = 36f;
        // Line height of the interface fonts in em.
        private const float LineHeight = 1.3f;

        private static readonly Color[] Palette = AsoPalette.Default();

        // In the order of AsoDiagnostics.groupTitles.
        private static readonly string[] Groups = { "Shared", "Local", "Scheduler", "Network", "Kernel" };
        private static readonly Rect[] GroupRects =
        {
            new Rect(32f, 96f, 384f, 400f), new Rect(448f, 96f, 384f, 348f), new Rect(448f, 460f, 384f, 114f),
            new Rect(864f, 96f, 384f, 192f), new Rect(864f, 304f, 384f, 114f),
        };

        [MenuItem("Tools/asoyon/Dev/Rebuild the debug panel")]
        public static void Rebuild()
        {
            // An existing part is changed in place, so the ids that other prefabs refer to stay the same.
            bool exists = File.Exists(PartPath);
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(PartPath) : new GameObject("Debug Panel", typeof(RectTransform));
            try
            {
                Build(root);
                PrefabUtility.SaveAsPrefabAsset(root, PartPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
            Debug.Log("[asoyon] Rebuilt " + PartPath);
        }

        // Also wires the close key. Safe to repeat.
        public static void Wire(AsoDiagnostics diagnostics, GameObject panel)
        {
            Transform root = panel.transform;
            diagnostics.panel = panel;
            diagnostics.titleText = Text(root, "Title");
            diagnostics.versionText = Text(root, "Version");
            diagnostics.groupTitles = Array.ConvertAll(Groups, name => Text(root, name + "/Title"));
            diagnostics.groupNames = Array.ConvertAll(Groups, name => Text(root, name + "/Names"));
            diagnostics.groupValues = Array.ConvertAll(Groups, name => Text(root, name + "/Values"));
            diagnostics.logText = Text(root, "Log/Text");
            diagnostics.palettes = AsoPalette.Choices(Palette);
            diagnostics.paint = panel.GetComponentsInChildren<Graphic>(true);
            diagnostics.paintToken = Array.ConvertAll(diagnostics.paint, graphic => Token(graphic.name));
            diagnostics.kernelGroup = (RectTransform)Child(root, "Kernel");
            diagnostics.rowHeight = RowPitch;
            diagnostics.vrScale = AsoUiBuilder.VrScale / AsoUiBuilder.DesktopScale;

            Button close = Child(root, "Close").GetComponent<Button>();
            UdonBehaviour udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(diagnostics);
            while (close.onClick.GetPersistentEventCount() > 0) UnityEventTools.RemovePersistentListener(close.onClick, 0);
            UnityEventTools.AddStringPersistentListener(close.onClick, udon.SendCustomEvent, nameof(AsoDiagnostics._ClosePanel));
            close.onClick.SetPersistentListenerState(0, UnityEventCallState.RuntimeOnly);
            EditorUtility.SetDirty(close);
            EditorUtility.SetDirty(diagnostics);
            UdonSharpEditorUtility.CopyProxyToUdon(diagnostics);
        }

        private static void Build(GameObject root)
        {
            RectTransform area = (RectTransform)root.transform;
            area.pivot = Vector2.one;
            area.sizeDelta = new Vector2(1280f, 936f);
            area.localScale = Vector3.one * 0.001f;

            Canvas canvas = AsoPrefabBuilder.Need<Canvas>(root);
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1;
            // The shader converts the colours: the canvas stores eight bits of linear light, which shifts the dark tones.
            canvas.vertexColorAlwaysGammaSpace = true;
            CanvasScaler scaler = AsoPrefabBuilder.Need<CanvasScaler>(root);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.dynamicPixelsPerUnit = 1f;
            AsoPrefabBuilder.Need<GraphicRaycaster>(root);
            AsoPrefabBuilder.Need<VRCUiShape>(root);
            // Without a collider the SDK adds one of its own size at build.
            BoxCollider touch = AsoPrefabBuilder.Need<BoxCollider>(root);
            touch.isTrigger = true;
            touch.size = new Vector3(1280f, 936f, 1f);
            touch.center = new Vector3(-640f, -468f, 0f);

            Shape(root, "round", 24f).raycastTarget = true;
            Label(area, "Title", new Rect(32f, 20f, 400f, 64f), 28f, true, TextAlignmentOptions.Left, "Diagnostics");
            Label(area, "Version", new Rect(700f, 20f - NoteRise, 500f, 64f), NoteSize, false, TextAlignmentOptions.Right, "");
            Close(area);
            for (int i = 0; i < Groups.Length; i++) Group(area, Groups[i], GroupRects[i]);

            RectTransform log = Part(area, "Log", new Rect(32f, 596f, 1216f, 308f));
            Rows(log, "Text", new Rect(0f, 14f - NoteRise, 1216f, 280f), NoteSize, LogPitch, TextAlignmentOptions.TopLeft);

            root.SetActive(false);
        }

        private static void Close(RectTransform area)
        {
            // A bare key: the ink of its icon ends on the margin.
            RectTransform close = Part(area, "Close", new Rect(1190f, 20f, 72f, 64f));
            Shape(close.gameObject, "empty", 0f).raycastTarget = true;
            RectTransform state = Part(close, "State", new Rect(33f, 7f, 50f, 50f));
            Image ring = Shape(state.gameObject, "empty", 12f);
            ring.raycastTarget = false;
            RectTransform icon = Part(close, "Icon", new Rect(44f, 18f, 28f, 28f));
            Image mark = Shape(icon.gameObject, "remove", 0f);
            mark.raycastTarget = false;

            Button button = AsoPrefabBuilder.Need<Button>(close.gameObject);
            AsoUiPanel.Swap(button, ring, Sprite("field_ring"), Sprite("ring_pressed"));
            button.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        private static void Group(RectTransform area, string name, Rect rect)
        {
            RectTransform group = Part(area, name, rect);
            Label(group, "Title", new Rect(0f, 0f, rect.width, 32f), 19f, true, TextAlignmentOptions.Left, name);
            float height = rect.height - HeaderHeight;
            Rows(group, "Names", new Rect(0f, HeaderHeight, rect.width, height), RowSize, RowPitch, TextAlignmentOptions.TopLeft);
            Rows(group, "Values", new Rect(0f, HeaderHeight, rect.width, height), RowSize, RowPitch, TextAlignmentOptions.TopRight);
        }

        private static void Rows(RectTransform parent, string name, Rect rect, float size, float pitch, TextAlignmentOptions align)
        {
            // The extra space of a row belongs half above and half below its line.
            rect.y += (pitch - size * LineHeight) * 0.5f;
            TextMeshProUGUI text = Label(parent, name, rect, size, false, align, "");
            text.lineSpacing = (pitch / size - LineHeight) * 100f;
        }

        private static TextMeshProUGUI Label(RectTransform parent, string name, Rect rect, float size, bool bold, TextAlignmentOptions align, string sample)
        {
            RectTransform part = Part(parent, name, rect);
            TextMeshProUGUI text = AsoPrefabBuilder.Need<TextMeshProUGUI>(part.gameObject);
            text.font = AsoUiAssets.LoadFont("Sans", bold ? "SemiBold" : "Medium");
            text.fontSize = size;
            text.color = Palette[Token(name)];
            text.alignment = align;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.richText = true;
            text.text = sample;
            return text;
        }

        private static Sprite Sprite(string name)
        {
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(AsoUiAssets.SheetPath).OfType<Sprite>().FirstOrDefault(candidate => candidate.name == name);
            if (sprite == null) throw new InvalidOperationException("No sprite " + name + " in " + AsoUiAssets.SheetPath);
            return sprite;
        }

        private static Image Shape(GameObject target, string sprite, float radius)
        {
            Image image = AsoPrefabBuilder.Need<Image>(target);
            image.sprite = Sprite(sprite);
            image.material = AsoUiAssets.Load<Material>(AsoUiAssets.MaterialPath);
            image.color = Palette[Token(target.name)];
            image.type = radius > 0f ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = radius > 0f ? SpriteRadius / radius : 1f;
            return image;
        }

        private static int Token(string part)
        {
            switch (part)
            {
                case "State": return AsoUI.PAL_LIT;
                case "Version":
                case "Names":
                case "Text": return AsoUI.PAL_SOFT;
                case "Title":
                case "Values":
                case "Icon": return AsoUI.PAL_TEXT;
                default: return AsoUI.PAL_PANEL;
            }
        }

        // x and y are measured from the top left corner of the parent.
        private static RectTransform Part(RectTransform parent, string name, Rect rect)
        {
            Transform found = parent.Find(name);
            RectTransform part = found != null ? (RectTransform)found : (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            part.SetParent(parent, false);
            part.SetAsLastSibling();
            part.anchorMin = part.anchorMax = part.pivot = new Vector2(0f, 1f);
            part.anchoredPosition = new Vector2(rect.x, -rect.y);
            part.sizeDelta = rect.size;
            return part;
        }

        private static Transform Child(Transform root, string path)
        {
            Transform child = root.Find(path);
            if (child == null) throw new InvalidOperationException("Missing " + path + " in " + root.name);
            return child;
        }

        private static TMP_Text Text(Transform root, string path)
        {
            return Child(root, path).GetComponent<TMP_Text>();
        }
    }
}
