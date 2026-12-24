// asoyon by y0f (jonathan)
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
    // Parts/Debug Panel. The part is the view alone: Wire connects it to the
    // AsoDiagnostics of the player it is placed in.
    public static class AsoDebugPanelBuilder
    {
        public const string PartPath = Pkg + "/Runtime/Prefabs/Parts/Debug Panel.prefab";

        private const string Pkg = "Packages/io.github.y0f.asoyon";
        private const string SheetPath = Pkg + "/Runtime/Textures/asoyon UI.png";
        private const string MaterialPath = Pkg + "/Runtime/Materials/asoyon UI.mat";
        private const string MediumPath = Pkg + "/Runtime/Fonts/asoyon Sans Medium.asset";
        private const string SemiBoldPath = Pkg + "/Runtime/Fonts/asoyon Sans SemiBold.asset";

        // The corners of the shapes in the sheet are 32 units wide.
        private const float SpriteRadius = 32f;
        private const float RowSize = 16f;
        private const float RowPitch = 26f;
        private const float NoteSize = 17f;
        private const float LogPitch = 28f;
        // The design is drawn by a browser, which rounds the baseline of this size up to a pixel.
        private const float NoteRise = 1.5f;
        private const float HeaderHeight = 36f;
        // Line height of the interface fonts in em.
        private const float LineHeight = 1.3f;

        private static readonly Color32 Panel = new Color32(0x23, 0x18, 0x29, 0xff);
        private static readonly Color32 Key = new Color32(0x3d, 0x2c, 0x47, 0xff);
        private static readonly Color32 Well = new Color32(0x16, 0x0f, 0x19, 0xff);
        private static readonly Color32 Bright = new Color32(0xf5, 0xea, 0xf2, 0xff);
        private static readonly Color32 Soft = new Color32(0xca, 0xba, 0xd2, 0xff);
        private static readonly Color32 Accent = new Color32(0xff, 0x8f, 0xc0, 0xff);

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

        // Every reference of the behaviour to its panel, and the close key. Safe to repeat.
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

            Canvas canvas = Need<Canvas>(root);
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1;
            // The shader converts the colours: the canvas would keep eight bits of linear light and shift the dark tones.
            canvas.vertexColorAlwaysGammaSpace = true;
            CanvasScaler scaler = Need<CanvasScaler>(root);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.dynamicPixelsPerUnit = 1f;
            Need<GraphicRaycaster>(root);
            Need<VRCUiShape>(root);
            // The SDK would add a collider of its own size at build; this one is the panel.
            BoxCollider touch = Need<BoxCollider>(root);
            touch.isTrigger = true;
            touch.size = new Vector3(1280f, 936f, 1f);
            touch.center = new Vector3(-640f, -468f, 0f);

            Shape(root, "round", Panel, 24f).raycastTarget = true;
            Label(area, "Title", new Rect(32f, 20f, 400f, 64f), 28f, true, Bright, TextAlignmentOptions.Left, "Diagnostics");
            Label(area, "Version", new Rect(660f, 20f - NoteRise, 500f, 64f), NoteSize, false, Soft, TextAlignmentOptions.Right, "");
            Close(area);
            for (int i = 0; i < Groups.Length; i++) Group(area, Groups[i], GroupRects[i]);

            RectTransform log = Part(area, "Log", new Rect(32f, 596f, 1216f, 308f));
            Shape(log.gameObject, "round", Well, 12f).raycastTarget = false;
            Rows(log, "Text", new Rect(20f, 14f - NoteRise, 1176f, 280f), NoteSize, LogPitch, Soft, TextAlignmentOptions.TopLeft);

            root.SetActive(false);
        }

        private static void Close(RectTransform area)
        {
            RectTransform close = Part(area, "Close", new Rect(1176f, 20f, 72f, 64f));
            Image key = Shape(close.gameObject, "round", Key, 14f);
            key.raycastTarget = true;
            RectTransform state = Part(close, "State", new Rect(0f, 0f, 72f, 64f));
            Image ring = Shape(state.gameObject, "hover", Color.white, 14f);
            ring.raycastTarget = false;
            RectTransform icon = Part(close, "Icon", new Rect(22f, 18f, 28f, 28f));
            Image mark = Shape(icon.gameObject, "remove", Bright, 0f);
            mark.raycastTarget = false;

            Button button = Need<Button>(close.gameObject);
            button.targetGraphic = ring;
            button.transition = Selectable.Transition.ColorTint;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Color none = Bright;
            none.a = 0f;
            button.colors = new ColorBlock
            {
                normalColor = none, highlightedColor = Bright, pressedColor = Accent, selectedColor = none, disabledColor = none, colorMultiplier = 1f,
            };
        }

        private static void Group(RectTransform area, string name, Rect rect)
        {
            RectTransform group = Part(area, name, rect);
            Label(group, "Title", new Rect(0f, 0f, rect.width, 32f), 19f, true, Bright, TextAlignmentOptions.Left, name);
            float height = rect.height - HeaderHeight;
            Rows(group, "Names", new Rect(0f, HeaderHeight, rect.width, height), RowSize, RowPitch, Soft, TextAlignmentOptions.TopLeft);
            Rows(group, "Values", new Rect(0f, HeaderHeight, rect.width, height), RowSize, RowPitch, Bright, TextAlignmentOptions.TopRight);
        }

        private static void Rows(RectTransform parent, string name, Rect rect, float size, float pitch, Color32 color, TextAlignmentOptions align)
        {
            // The extra space of a row belongs half above and half below its line.
            rect.y += (pitch - size * LineHeight) * 0.5f;
            TextMeshProUGUI text = Label(parent, name, rect, size, false, color, align, "");
            text.lineSpacing = (pitch / size - LineHeight) * 100f;
        }

        private static TextMeshProUGUI Label(RectTransform parent, string name, Rect rect, float size, bool bold, Color32 color, TextAlignmentOptions align, string sample)
        {
            RectTransform part = Part(parent, name, rect);
            TextMeshProUGUI text = Need<TextMeshProUGUI>(part.gameObject);
            text.font = Load<TMP_FontAsset>(bold ? SemiBoldPath : MediumPath);
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.richText = true;
            text.text = sample;
            return text;
        }

        private static Image Shape(GameObject target, string sprite, Color color, float radius)
        {
            Image image = Need<Image>(target);
            image.sprite = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().FirstOrDefault(candidate => candidate.name == sprite);
            if (image.sprite == null) throw new InvalidOperationException("No sprite " + sprite + " in " + SheetPath);
            image.material = Load<Material>(MaterialPath);
            image.color = color;
            image.type = radius > 0f ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = radius > 0f ? SpriteRadius / radius : 1f;
            return image;
        }

        // x and y from the top left corner of the parent, as the design gives them.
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

        private static T Need<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }

        private static T Load<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException("Missing " + path);
            return asset;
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
