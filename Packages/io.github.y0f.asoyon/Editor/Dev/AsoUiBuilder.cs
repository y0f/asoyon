// asoyon by y0f (jonathan)
using System;
using System.IO;
using TMPro;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;

namespace Asoyon.Editor
{
    // Builds Parts/Controls.prefab and Parts/Remote.prefab.
    public static class AsoUiBuilder
    {
        public const string ControlsPath = AsoUiAssets.Pkg + "/Runtime/Prefabs/Parts/Controls.prefab";
        public const string RemotePath = AsoUiAssets.Pkg + "/Runtime/Prefabs/Parts/Remote.prefab";
        public const string OverlayMaterialPath = AsoUiAssets.Pkg + "/Runtime/Materials/asoyon Overlay.mat";

        // Metres for one canvas unit.
        // The bar is as wide as the packaged screen.
        public const float DesktopScale = AsoPrefabBuilder.PackagedScreenWidth / ScreenWidth;
        public const float VrScale = 0.001f;
        public const float RemoteScale = 0.0005f;

        private const float ScreenWidth = 1376;
        private const float ScreenHeight = 774;
        private const float ScreenGap = 14;
        private const float SideGap = 16;
        private const float SideHeight = 988;

        private static readonly int[] ListPages = { AsoUI.PG_QUEUE, AsoUI.PG_PLAYLISTS, AsoUI.PG_HISTORY, AsoUI.PG_PLAYLIST };
        private static readonly int[] TabPages = { AsoUI.PG_QUEUE, AsoUI.PG_PLAYLISTS, AsoUI.PG_HISTORY };
        private static readonly string[] TabKeys = { "ui.queue", "ui.playlists", "ui.history" };
        private static readonly int[] PickPages = { AsoUI.PG_LANGUAGE, AsoUI.PG_TRACKS, AsoUI.PG_HOST };

        private struct Kit
        {
            public string name;
            public float pad;
            public bool small, vr;
        }

        private static readonly Kit Desktop = new Kit { name = "desktop", pad = 24, small = true };
        private static readonly Kit Vr = new Kit { name = "vr", pad = 28, vr = true };
        private static readonly Kit Phone = new Kit { name = "phone", pad = 28 };

        [MenuItem("Tools/asoyon/Dev/Rebuild interface prefabs")]
        public static void Build()
        {
            AsoUiText.Ensure();
            OverlayMaterial();
            Save(Controls(), ControlsPath);
            Save(Remote(), RemotePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[asoyon] Built the interface prefabs.");
        }

        private static void Save(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
            UnityEngine.Object.DestroyImmediate(root);
            if (!saved) throw new InvalidOperationException("Could not save " + path);
            AsoPrefabIds.Apply(path);
        }

        private static Material OverlayMaterial()
        {
            if (!File.Exists(OverlayMaterialPath)) AsoDevSkeleton.CreateInPackage(new Material(Shader.Find("asoyon/Overlay")), OverlayMaterialPath);
            return AsoUiAssets.Load<Material>(OverlayMaterialPath);
        }

        // The origin of the prefab is the middle of the lower edge of the screen, 14 units above the bar.
        private static GameObject Controls()
        {
            GameObject root = new GameObject("Controls");
            AsoUiPanel p = new AsoUiPanel(root, AsoUI.LAYOUT_COUNT);

            p.Begin(AsoUI.LAYOUT_DESKTOP);
            GameObject desktop = Child(root, "Desktop", new Vector3(0, -ScreenGap * DesktopScale, 0));
            RectTransform bar = Surface(desktop, "Bar", ScreenWidth, 200, DesktopScale, new Vector3(-ScreenWidth / 2, 0, 0) * DesktopScale);
            DesktopBar(p, bar);
            RectTransform side = Surface(desktop, "Side Panel", 448, SideHeight, DesktopScale, new Vector3(ScreenWidth / 2 + SideGap, ScreenHeight + ScreenGap, 0) * DesktopScale);
            int[] all = new int[AsoUI.PG_ADD_LINK];
            for (int i = 0; i < all.Length; i++) all[i] = i;
            p.Pages(side.gameObject, all);
            DesktopSide(p, side);
            p.End();

            p.Begin(AsoUI.LAYOUT_VR);
            GameObject vr = Child(root, "VR", new Vector3(0, -ScreenGap * DesktopScale, 0));
            RectTransform panel = Surface(vr, "Panel", 1440, 960, VrScale, new Vector3(-720, 0, 0) * VrScale);
            VrLeft(p, Pane(p, panel, "Left", 0, 0, 640, 960, AsoUI.PAL_PANEL, 32, "round_left"));
            VrRight(p, Pane(p, panel, "Right", 640, 0, 800, 960, AsoUI.PAL_PANE, 32, "round_right"));
            p.End();

            p.Begin(AsoUI.LAYOUT_MOBILE);
            GameObject phone = Child(root, "Mobile", Vector3.zero);
            RectTransform column = Surface(phone, "Column", 720, 1300, 1f, new Vector3(-360, 0, 0));
            PhoneColumn(p, column);
            p.End();

            AsoUI ui = p.ui;
            ui.desktopRoot = desktop;
            ui.vrRoot = vr;
            ui.mobileRoot = phone;
            ui.columnHeight = 1300;
            ui.columnUnder = new Vector3(0, -ScreenGap * DesktopScale, 0);
            ui.columnUnderScale = ScreenWidth * DesktopScale / 720;
            ui.columnBesideScale = SideHeight * DesktopScale / 1300;
            ui.columnBeside = new Vector3((ScreenWidth / 2 + SideGap) * DesktopScale + 360 * ui.columnBesideScale, ScreenHeight * DesktopScale, 0);
            phone.transform.localPosition = ui.columnBeside;
            phone.transform.localScale = Vector3.one * ui.columnBesideScale;
            vr.SetActive(false);
            phone.SetActive(false);

            AsoOverlay overlay = OverlayPart(root, ui);
            GameObject keys = Child(root, "Shortcuts", Vector3.zero);
            AsoShortcuts shortcuts = keys.AddUdonSharpComponent<AsoShortcuts>();
            shortcuts.radius = 10f;
            shortcuts.screens = new Transform[0];
            shortcuts.overlay = overlay;
            shortcuts.panels = new[] { ui };
            UdonSharpEditorUtility.CopyProxyToUdon(shortcuts);
            ui.overlay = overlay;
            p.Finish();
            return root;
        }

        private static AsoOverlay OverlayPart(GameObject root, AsoUI ui)
        {
            GameObject host = Child(root, "Overlay", Vector3.zero);
            AsoOverlay overlay = host.AddUdonSharpComponent<AsoOverlay>();
            GameObject picture = Child(host, "Picture", Vector3.zero);
            picture.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            MeshRenderer renderer = picture.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = OverlayMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            // Above everything the world draws; the subtitles come after it.
            renderer.sortingOrder = 32000;
            picture.SetActive(false);
            GameObject subtitles = Child(host, "Subtitles", Vector3.zero);
            subtitles.SetActive(false);
            AsoPrefabBuilder.ViewLines(subtitles.transform);
            overlay.ui = ui;
            overlay.picture = renderer;
            overlay.subtitles = subtitles.transform;
            overlay.radius = 10f;
            overlay.screens = new Transform[0];
            UdonSharpEditorUtility.CopyProxyToUdon(overlay);
            return overlay;
        }

        private static GameObject Child(GameObject parent, string name, Vector3 position)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            child.transform.localPosition = position;
            return child;
        }

        // A world-space canvas that takes the laser. Its origin is the top left corner.
        private static RectTransform Surface(GameObject parent, string name, float w, float h, float scale, Vector3 position)
        {
            RectTransform rect = Sheet(parent, name, w, h, scale, position);
            rect.gameObject.AddComponent<GraphicRaycaster>();
            // The SDK would add a solid box, which blocks players.
            BoxCollider touch = rect.gameObject.AddComponent<BoxCollider>();
            touch.isTrigger = true;
            touch.size = new Vector3(w, h, 1);
            touch.center = new Vector3(w / 2, -h / 2, 0);
            rect.gameObject.AddComponent<VRCUiShape>();
            return rect;
        }

        private static RectTransform Sheet(GameObject parent, string name, float w, float h, float scale, Vector3 position)
        {
            RectTransform rect = AsoUiPanel.Box(parent.transform, name, 0, 0, w, h);
            rect.localPosition = position;
            rect.localScale = new Vector3(scale, scale, scale);
            Canvas canvas = rect.gameObject.AddComponent<Canvas>();
            canvas.vertexColorAlwaysGammaSpace = true;
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1;
            CanvasScaler scaler = rect.gameObject.AddComponent<CanvasScaler>();
            // Only the letters of the link fields are rasterised at this density.
            scaler.dynamicPixelsPerUnit = 2;
            return rect;
        }

        private static RectTransform Pane(AsoUiPanel p, Transform parent, string name, float x, float y, float w, float h, int token, float radius, string shape = "round")
        {
            return p.Shape(parent, name, x, y, w, h, token, radius, shape, true).rectTransform;
        }

        // Its own canvas, so that the clock does not rebuild the rest of the panel every second.
        private static RectTransform Clock(RectTransform parent, float h)
        {
            RectTransform clock = AsoUiPanel.Box(parent, "Clock", 0, 0, parent.sizeDelta.x, h);
            AsoUiPanel.OwnCanvas(clock, true);
            return clock;
        }

        // Desktop

        private static void DesktopBar(AsoUiPanel p, RectTransform canvas)
        {
            RectTransform bar = Pane(p, canvas, "Bar", 0, 0, ScreenWidth, 200, AsoUI.PAL_PANEL, 20);
            p.PutPlain(AsoUI.T_TITLE, p.Text(bar, "Title", 24, 20, 760, 40, 30, 600, AsoUI.PAL_TEXT));
            p.Status(bar, 792, 20, 560, 40, 17, 13, 2, 22, 8);
            RectTransform clock = Clock(bar, 120);
            p.Put(AsoUI.T_ELAPSED, p.Text(clock, "Elapsed", 24, 72, 96, 44, 22, 600, AsoUI.PAL_TEXT));
            p.Put(AsoUI.T_DURATION, p.Text(clock, "Duration", 1262, 72, 90, 44, 22, 500, AsoUI.PAL_SOFT, 2));
            p.LiveBadge(clock, 1290, 80, 62, 28, 17, 12);
            p.Seek(clock, 128, 72, 1124, 44, 12, new Vector2(8, 32), 16);
            p.Bank(bar, 24, 126, 52, new float[] { 56, 80, 56, 56 }, 24, 12);

            Button Ghost(int k, string name, float x, float w, string icon, float size, int extras, string method, string tip)
            {
                Button button = p.Key(bar, k, name, AsoUiPanel.At(x, 126, w, 52, size, 12, 0, 0, AsoUI.STYLE_GHOST, extras), icon, null, false, method);
                p.Tip(button, tip);
                return button;
            }

            Ghost(AsoUI.K_REPEAT, "Repeat", 302, 44, "repeat_all", 24, AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_Repeat), nameof(AsoUI._UI_TipRepeat));
            Ghost(AsoUI.K_SHUFFLE, "Shuffle", 350, 44, "shuffle", 24, AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_Shuffle), nameof(AsoUI._UI_TipShuffle));
            Ghost(AsoUI.K_AB, "A-B Loop", 398, 44, "ab_loop", 24, AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_AB), nameof(AsoUI._UI_TipAB));
            AsoUiPanel.Look speed = AsoUiPanel.At(446, 126, 56, 52, 24, 12, 0, 0, AsoUI.STYLE_GHOST, AsoUiPanel.MarkAndDot);
            speed.glyph = "1\u00D7";
            speed.glyphSize = 19;
            p.Tip(p.Key(bar, AsoUI.K_SPEED, "Speed", speed, null, null, false, nameof(AsoUI._UI_Speed)), nameof(AsoUI._UI_TipSpeed));

            RectTransform hides = AsoUiPanel.Box(bar, "Beside Speed", 0, 0, 0, 0);
            p.ui.speedHides[AsoUI.LAYOUT_DESKTOP] = hides.gameObject;
            p.Key(hides, AsoUI.K_LOCK, "Lock", AsoUiPanel.At(514, 126, 208, 52, 22, 12, 17, 13, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "unlock", "ui.open", true, nameof(AsoUI._UI_Lock));
            Runtime(p.ui.keyLabel[AsoUI.K_LOCK]);
            p.SpeedBox(bar, 514, 126, 208, 52, 17, 20, 10, 4);

            p.Fit(p.Text(bar, "Only You", 730, 126, 92, 52, 16, 500, AsoUI.PAL_SOFT, 0, "", "ui.onlyyou"), 12, 2);
            Ghost(AsoUI.K_MUTE, "Mute", 830, 44, "volume", 26, 0, nameof(AsoUI._UI_Mute), nameof(AsoUI._UI_TipMute));
            p.Volume(bar, 882, 126, 120, 52, 6, 18);
            p.Put(AsoUI.T_VOLUME, p.Text(bar, "Volume Value", 1004, 126, 40, 52, 17, 500, AsoUI.PAL_SOFT, 2));
            Ghost(AsoUI.K_SUBTITLES, "Subtitles", 1068, 44, "subtitles", 24, AsoUiPanel.Mark, nameof(AsoUI._UI_SubtitleKey), nameof(AsoUI._UI_TipSubtitles));
            Ghost(AsoUI.K_RESYNC, "Resync", 1116, 44, "resync", 24, 0, nameof(AsoUI._UI_Resync), nameof(AsoUI._UI_TipResync));
            Ghost(AsoUI.K_RELOAD, "Reload", 1164, 44, "reload", 24, 0, nameof(AsoUI._UI_Reload), nameof(AsoUI._UI_TipReload));
            Ghost(AsoUI.K_SETTINGS, "Settings", 1212, 44, "settings", 24, AsoUiPanel.Mark, nameof(AsoUI._UI_Settings), nameof(AsoUI._UI_TipSettings));
            Ghost(AsoUI.K_FULLSCREEN, "Fullscreen", 1260, 44, "fullscreen", 24, 0, nameof(AsoUI._UI_Fullscreen), nameof(AsoUI._UI_TipFullscreen));
            Ghost(AsoUI.K_LIST, "List", 1308, 44, "queue", 24, AsoUiPanel.Mark, nameof(AsoUI._UI_List), nameof(AsoUI._UI_TipList));

            RectTransform tip = p.Shape(canvas, "Hover Label", 0, 208, 80, 32, AsoUI.PAL_KEY, 8).rectTransform;
            tip.pivot = new Vector2(0.5f, 1f);
            TextMeshProUGUI label = p.Text(tip, "Label", 0, 0, 80, 32, 16, 500, AsoUI.PAL_TEXT, 1);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.overflowMode = TextOverflowModes.Overflow;
            p.Put(AsoUI.T_TIP, label);
            p.ui.tip = tip;
            tip.gameObject.SetActive(false);
        }

        // A label that AsoUI writes itself: the sample in the prefab stays, the language bake leaves it alone.
        private static void Runtime(TextMeshProUGUI label)
        {
            AsoLocalizedText localized = label.GetComponent<AsoLocalizedText>();
            if (localized != null) UnityEngine.Object.DestroyImmediate(localized);
        }

        private static void DesktopSide(AsoUiPanel p, RectTransform canvas)
        {
            const float w = 448;
            const float pad = 24;
            RectTransform lists = p.Group(canvas, "Lists", ListPages);
            RectTransform listPane = Pane(p, lists, "Pane", 0, 0, w, 784, AsoUI.PAL_PANEL, 20, "round_top");
            RectTransform add = Pane(p, lists, "Add", 0, 784, w, 204, AsoUI.PAL_PANE, 20, "round_bottom");
            RectTransform settings = p.Group(canvas, "Settings", AsoUI.PG_GENERAL, AsoUI.PG_HOST, AsoUI.PG_LANGUAGE, AsoUI.PG_TRACKS, AsoUI.PG_ADD_SUBTITLE);
            RectTransform pane = Pane(p, settings, "Pane", 0, 0, w, SideHeight, AsoUI.PAL_PANEL, 20);

            RectTransform tabs = p.Group(listPane, "Tabs", TabPages);
            p.Tabs(tabs, AsoUI.TABS_LIST, 24, 0, 64, 400, 19, 32, 15, TabPages, TabKeys);
            RectTransform head = p.Group(listPane, "Playlist", AsoUI.PG_PLAYLIST);
            Plain(p.Put(AsoUI.T_LIST_NAME, p.Header(head, 48, 8, 56, w, 20, 24, 16)));
            AsoUiPanel.RowLook look = new AsoUiPanel.RowLook { pad = pad, number = 32, size = 18, sub = 15, tag = 58, status = 96 };
            p.Pool(listPane, AsoUI.POOL_LIST, 64, w, 54, 12, 12, look, 440, ListPages);

            Strips(p, listPane, 724, w, 44, pad, 16, 20, 12, 10, new[] { 160f, 72, 72, 72 }, 124, 0, 160, Desktop);
            RectTransform error = p.Group(listPane, "Link Error", ListPages);
            RectTransform errorBox = AsoUiPanel.Box(error, "Message", 0, 0, 0, 0);
            p.Put(AsoUI.T_LINK_ERROR, p.Notice(errorBox, "Error", 24, 724, 400, 44, "warning", 22, 10, 16, 13, AsoUI.PAL_WARN, out _));
            p.ui.linkErrorBox[AsoUI.LAYOUT_DESKTOP] = errorBox.gameObject;
            errorBox.gameObject.SetActive(false);

            p.Field(add, AsoUI.F_MAIN, "Link", 24, 20, 400, 48, 12, 14, "link", 20, 12, 17, 13, "ui.link.paste", nameof(AsoUI._UI_FocusMain));
            p.Field(add, AsoUI.F_ALTERNATE, "Alternate Link", 24, 76, 400, 48, 12, 14, "link_alternate", 20, 12, 17, 13, "ui.link.alt.phones", nameof(AsoUI._UI_FocusAlternate));
            p.Switch(add, AsoUI.W_LIVE, "Live", 24, 138, 120, 44, 0, 28, nameof(AsoUI._UI_LinkLive));
            p.SwitchLabel(AsoUI.W_LIVE, p.Fit(p.Text(add, "Live Label", 82, 138, 62, 44, 17, 500, AsoUI.PAL_TEXT, 0, "", "ui.live"), 13));
            p.Key(add, AsoUI.K_LINK_PLAY, "Play Now", AsoUiPanel.At(152, 136, 124, 48, 20, 12, 17, 13, AsoUI.STYLE_KEY, AsoUiPanel.Dot), null, "ui.playnow", true, nameof(AsoUI._UI_LinkPlay));
            p.Key(add, AsoUI.K_LINK_ADD, "Add", AsoUiPanel.At(284, 136, 140, 48, 20, 12, 17, 13, AsoUI.STYLE_STRONG, AsoUiPanel.Dot), null, "ui.add", true, nameof(AsoUI._UI_LinkAdd));
            Runtime(p.ui.keyLabel[AsoUI.K_LINK_ADD]);

            RectTransform pageTabs = p.Group(pane, "Tabs", AsoUI.PG_GENERAL, AsoUI.PG_HOST);
            p.Tabs(pageTabs, AsoUI.TABS_SETTINGS, 24, 0, 64, 400, 19, 32, 15, new[] { AsoUI.PG_GENERAL, AsoUI.PG_HOST }, new[] { "ui.settings", "ui.host" });
            RectTransform general = p.Group(pane, "General", AsoUI.PG_GENERAL);
            float y = General(p, general, 64, w, 49, 17, Desktop, true);
            y = Picture(p, general, y, w, 49, 17, Desktop, true);
            Subtitles(p, general, y, w, 49, 17, Desktop, true);

            RectTransform host = p.Group(pane, "Host", AsoUI.PG_HOST);
            Host(p, host, Desktop, w, 64, 49, 36, 212, 48, 30, 17, 16, 928, 44, 136, 15, 20, 12, 12);
            RectTransform pages = p.Group(pane, "Page", AsoUI.PG_LANGUAGE, AsoUI.PG_TRACKS, AsoUI.PG_ADD_SUBTITLE);
            p.Put(AsoUI.T_PAGE_TITLE, p.Header(pages, 48, 8, 56, w, 20, 24, 0));
            p.Pool(pane, AsoUI.POOL_PICK, 64, w, 54, 16, 16, look, 440, PickPages);
            p.Pick(AsoUI.PICK_LANGUAGE, 64, 54, 16, 18, 15);
            p.Pick(AsoUI.PICK_TRACKS, 64, 54, 16, 18, 15);
            p.Pick(AsoUI.PICK_PLAYERS, HostListTop(Desktop, 64, 49, 48, 30), 54, 10, 18, 15);
            TracksStrip(p, pane, 928, w, 44, pad, 136, 256, 16, 20, 12, 10);
            AddSubtitle(p, p.Group(pane, "Add Subtitle", AsoUI.PG_ADD_SUBTITLE), w, Desktop);
        }

        // VR

        private static void VrLeft(AsoUiPanel p, RectTransform pane)
        {
            p.PutPlain(AsoUI.T_TITLE, p.TwoLines(pane, "Title", 36, 26, 568, 42, 50, 600, AsoUI.PAL_TEXT));
            p.StatusLong(pane, 49, 151, 28, 76, 134, 528, 25, 32);
            p.Put(AsoUI.T_STATUS, p.Fit(p.Text(pane, "Status", 36, 134, 568, 34, 26, 500, AsoUI.PAL_SOFT), 18));
            RectTransform clock = Clock(pane, 330);
            p.Put(AsoUI.T_ELAPSED, p.Text(clock, "Elapsed", 36, 202, 250, 52, 42, 600, AsoUI.PAL_TEXT));
            p.Put(AsoUI.T_DURATION, p.Text(clock, "Duration", 404, 205.8f, 200, 52, 32, 500, AsoUI.PAL_SOFT, 2));
            p.LiveBadge(clock, 508, 210, 96, 40, 25, 18);
            p.Seek(clock, 36, 258, 568, 68, 16, new Vector2(10, 40), 22);
            p.Bank(pane, 36, 342, 108, new float[] { 132, 168, 132, 130 }, 44, 16);

            Button Tile(Transform parent, int k, string name, float x, float y, string icon, string key, int extras, string method)
            {
                return p.Key(parent, k, name, AsoUiPanel.At(x, y, 184, 88, 32, 16, 22, 17, AsoUI.STYLE_KEY, extras), icon, key, false, method);
            }

            Tile(pane, AsoUI.K_REPEAT, "Repeat", 36, 482, "repeat_all", "ui.repeat", AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_Repeat));
            Runtime(p.ui.keyLabel[AsoUI.K_COUNT + AsoUI.K_REPEAT]);
            Tile(pane, AsoUI.K_SHUFFLE, "Shuffle", 228, 482, "shuffle", "ui.shuffle", AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_Shuffle));
            Tile(pane, AsoUI.K_AB, "A-B Loop", 420, 482, "ab_loop", "ui.ab", AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_AB));
            AsoUiPanel.Look speed = AsoUiPanel.At(36, 578, 184, 88, 32, 16, 22, 17, AsoUI.STYLE_KEY, AsoUiPanel.MarkAndDot);
            speed.glyph = "1\u00D7";
            p.Key(pane, AsoUI.K_SPEED, "Speed", speed, null, "ui.speed", false, nameof(AsoUI._UI_Speed));
            RectTransform hides = AsoUiPanel.Box(pane, "Beside Speed", 0, 0, 0, 0);
            p.ui.speedHides[AsoUI.LAYOUT_VR] = hides.gameObject;
            p.Key(hides, AsoUI.K_LOCK, "Lock", AsoUiPanel.At(228, 578, 376, 88, 32, 16, 24, 18, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "unlock", "ui.open", true, nameof(AsoUI._UI_Lock));
            Runtime(p.ui.keyLabel[AsoUI.K_COUNT + AsoUI.K_LOCK]);
            p.SpeedBox(pane, 228, 578, 376, 88, 26, 32, 16, 8);

            p.Text(pane, "Only You", 36, 692, 568, 34, 24, 500, AsoUI.PAL_SOFT, 0, "", "ui.onlyyou");
            p.Key(pane, AsoUI.K_MUTE, "Mute", AsoUiPanel.At(36, 734, 88, 76, 36, 16), "volume", null, false, nameof(AsoUI._UI_Mute));
            p.Volume(pane, 152, 734, 356, 76, 12, 40);
            p.Put(AsoUI.T_VOLUME, p.Text(pane, "Volume Value", 524, 734, 80, 76, 32, 500, AsoUI.PAL_TEXT, 2));
            Tile(pane, AsoUI.K_SUBTITLES, "Subtitles", 36, 836, "subtitles", "ui.subtitles", AsoUiPanel.Mark, nameof(AsoUI._UI_SubtitleKey));
            Tile(pane, AsoUI.K_RESYNC, "Resync", 228, 836, "resync", "ui.resync", 0, nameof(AsoUI._UI_Resync));
            Runtime(p.ui.keyLabel[AsoUI.K_COUNT + AsoUI.K_RESYNC]);
            Tile(pane, AsoUI.K_RELOAD, "Reload", 420, 836, "reload", "ui.reload", 0, nameof(AsoUI._UI_Reload));
        }

        private static void VrRight(AsoUiPanel p, RectTransform pane)
        {
            const float w = 800;
            RectTransform tabs = p.Group(pane, "Tabs", TabPages);
            p.Tabs(tabs, AsoUI.TABS_LIST, 28, 14, 88, 640, 28, 40, 20, TabPages, TabKeys);
            RectTransform gear = p.Group(pane, "Gear", ListPages);
            p.Key(gear, AsoUI.K_SETTINGS, "Settings", AsoUiPanel.At(692, 18, 80, 80, 36, 16), "settings", null, false, nameof(AsoUI._UI_Settings));
            RectTransform head = p.Group(pane, "Playlist", AsoUI.PG_PLAYLIST);
            Plain(p.Put(AsoUI.T_LIST_NAME, p.Header(head, 80, 18, 76, w - 110, 30, 36, 24)));
            AsoUiPanel.RowLook look = new AsoUiPanel.RowLook { pad = 28, number = 48, size = 27, sub = 22, tag = 76, status = 144 };
            p.Pool(pane, AsoUI.POOL_LIST, 112, w, 86, 8, 8, look, 788, ListPages);
            Strips(p, pane, 836, w, 88, 28, 22, 32, 16, 16, new[] { 180f, 180, 180, 180 }, 180, 180, 180, Vr);

            int[] settings = { AsoUI.PG_GENERAL, AsoUI.PG_PICTURE, AsoUI.PG_SUBTITLES, AsoUI.PG_HOST };
            RectTransform pageTabs = p.Group(pane, "Settings Tabs", settings);
            p.Tabs(pageTabs, AsoUI.TABS_SETTINGS, 28, 14, 88, 640, 26, 40, 18, settings, new[] { "ui.general", "ui.picture", "ui.subtitles", "ui.host" });
            p.Key(pageTabs, -1, "Close", AsoUiPanel.At(692, 18, 80, 80, 36, 16), "remove", null, false, nameof(AsoUI._UI_Close));
            General(p, p.Group(pane, "General", AsoUI.PG_GENERAL), 120, w, 96, 26, Vr, false);
            Picture(p, p.Group(pane, "Picture", AsoUI.PG_PICTURE), 120, w, 96, 26, Vr, false);
            Subtitles(p, p.Group(pane, "Subtitles", AsoUI.PG_SUBTITLES), 120, w, 96, 26, Vr, false);
            Host(p, p.Group(pane, "Host", AsoUI.PG_HOST), Vr, w, 112, 80, 76, 360, 80, 30, 26, 25, 836, 88, 244, 24, 32, 16, 16);

            RectTransform pages = p.Group(pane, "Page", AsoUI.PG_LANGUAGE, AsoUI.PG_TRACKS, AsoUI.PG_ADD_SUBTITLE, AsoUI.PG_ADD_LINK);
            p.Put(AsoUI.T_PAGE_TITLE, p.Header(pages, 80, 14, 76, w, 30, 36, 0));
            p.Pool(pane, AsoUI.POOL_PICK, 112, w, 86, 8, 8, look, 788, PickPages);
            p.Pick(AsoUI.PICK_LANGUAGE, 112, 86, 8, 27, 22);
            p.Pick(AsoUI.PICK_TRACKS, 112, 86, 8, 27, 22);
            p.Pick(AsoUI.PICK_PLAYERS, HostListTop(Vr, 112, 80, 80, 30), 84, 4, 26, 21);
            TracksStrip(p, pane, 836, w, 88, 28, 180, 376, 22, 32, 16, 16);
            AddLink(p, p.Group(pane, "Add Link", AsoUI.PG_ADD_LINK), w);
            AddSubtitle(p, p.Group(pane, "Add Subtitle", AsoUI.PG_ADD_SUBTITLE), w, Vr);
        }

        // Phone

        private static void PhoneColumn(AsoUiPanel p, RectTransform canvas)
        {
            const float w = 720;
            RectTransform main = p.Group(canvas, "Main", ListPages);
            RectTransform top = Pane(p, main, "Top", 0, 0, w, 652, AsoUI.PAL_PANEL, 24, "round_top");
            RectTransform low = Pane(p, main, "Low", 0, 652, w, 648, AsoUI.PAL_PANE, 24, "round_bottom");
            PhoneTop(p, top);

            RectTransform tabs = p.Group(low, "Tabs", TabPages);
            p.Tabs(tabs, AsoUI.TABS_LIST, 28, 4, 76, 568, 26, 32, 18, TabPages, TabKeys);
            p.Key(low, AsoUI.K_SETTINGS, "Settings", AsoUiPanel.At(620, 8, 72, 68, 34, 14), "settings", null, false, nameof(AsoUI._UI_Settings));
            RectTransform head = p.Group(low, "Playlist", AsoUI.PG_PLAYLIST);
            Plain(p.Put(AsoUI.T_LIST_NAME, p.Header(head, 68, 8, 72, w - 100, 28, 36, 22)));
            AsoUiPanel.RowLook look = new AsoUiPanel.RowLook { pad = 28, number = 44, size = 25, sub = 21, tag = 72, status = 144 };
            p.Pool(low, AsoUI.POOL_LIST, 84, w, 76, 6, 6, look, 710, ListPages);
            Strips(p, low, 552, w, 80, 28, 20, 30, 15, 14, new[] { 160f, 160, 160, 160 }, 160, 160, 160, Phone);

            RectTransform rest = p.Group(canvas, "Pages", AsoUI.PG_GENERAL, AsoUI.PG_HOST, AsoUI.PG_LANGUAGE, AsoUI.PG_TRACKS, AsoUI.PG_ADD_SUBTITLE, AsoUI.PG_ADD_LINK);
            RectTransform pane = Pane(p, rest, "Pane", 0, 0, w, 1300, AsoUI.PAL_PANEL, 24);
            int[] settings = { AsoUI.PG_GENERAL, AsoUI.PG_HOST };
            RectTransform pageTabs = p.Group(pane, "Tabs", settings);
            p.Tabs(pageTabs, AsoUI.TABS_SETTINGS, 28, 8, 76, 568, 28, 32, 18, settings, new[] { "ui.settings", "ui.host" });
            p.Key(pageTabs, -1, "Close", AsoUiPanel.At(620, 12, 72, 68, 34, 14), "remove", null, false, nameof(AsoUI._UI_Close));
            RectTransform general = p.Group(pane, "General", AsoUI.PG_GENERAL);
            float y = General(p, general, 86, w, 71, 24, Phone, true);
            y = Picture(p, general, y, w, 71, 24, Phone, true);
            Subtitles(p, general, y, w, 71, 24, Phone, true);
            Host(p, p.Group(pane, "Host", AsoUI.PG_HOST), Phone, w, 88, 72, 60, 330, 72, 30, 24, 22, 1204, 80, 212, 21, 32, 16, 14);

            p.Put(AsoUI.T_PAGE_TITLE, p.Header(p.Group(pane, "Page", AsoUI.PG_LANGUAGE, AsoUI.PG_TRACKS, AsoUI.PG_ADD_SUBTITLE, AsoUI.PG_ADD_LINK), 80, 8, 72, w, 30, 36, 0));
            p.Pool(pane, AsoUI.POOL_PICK, 92, w, 76, 15, 15, look, 710, PickPages);
            p.Pick(AsoUI.PICK_LANGUAGE, 92, 76, 15, 25, 21);
            p.Pick(AsoUI.PICK_TRACKS, 92, 76, 14, 25, 21);
            p.Pick(AsoUI.PICK_PLAYERS, HostListTop(Phone, 88, 72, 72, 30), 76, 10, 24, 20);
            TracksStrip(p, pane, 1196, w, 80, 28, 200, 456, 21, 30, 15, 14);
            AddLink(p, p.Group(pane, "Add Link", AsoUI.PG_ADD_LINK), w);
            AddSubtitle(p, p.Group(pane, "Add Subtitle", AsoUI.PG_ADD_SUBTITLE), w, Phone);
        }

        private static void PhoneTop(AsoUiPanel p, RectTransform pane)
        {
            const int layout = AsoUI.LAYOUT_MOBILE * AsoUI.K_COUNT;
            p.PutPlain(AsoUI.T_TITLE, p.Text(pane, "Title", 28, 22, 664, 42, 32, 600, AsoUI.PAL_TEXT));
            p.Status(pane, 28, 64, 664, 32, 23, 16, 0, 26, 10);
            RectTransform clock = Clock(pane, 200);
            p.Seek(clock, 28, 106, 664, 68, 16, new Vector2(10, 40), 20);
            p.Put(AsoUI.T_ELAPSED, p.Text(clock, "Elapsed", 28, 164, 200, 34, 26, 600, AsoUI.PAL_TEXT));
            p.Put(AsoUI.T_DURATION, p.Text(clock, "Duration", 492, 164, 200, 34, 26, 500, AsoUI.PAL_SOFT, 2));
            p.LiveBadge(clock, 608, 164, 84, 34, 22, 15);
            p.Bank(pane, 28, 212, 96, new float[] { 154, 198, 154, 152 }, 40, 16);

            RectTransform hides = AsoUiPanel.Box(pane, "Beside Speed", 0, 0, 0, 0);
            p.ui.speedHides[AsoUI.LAYOUT_MOBILE] = hides.gameObject;
            AsoUiPanel.Look Tile(int column, int extras)
            {
                return AsoUiPanel.At(28 + column * 134.4f, 320, 126.4f, 80, 30, 14, 20, 15, AsoUI.STYLE_KEY, extras);
            }

            p.Key(hides, AsoUI.K_REPEAT, "Repeat", Tile(0, AsoUiPanel.MarkAndDot), "repeat_all", "ui.repeat", false, nameof(AsoUI._UI_Repeat));
            Runtime(p.ui.keyLabel[layout + AsoUI.K_REPEAT]);
            p.Key(hides, AsoUI.K_SHUFFLE, "Shuffle", Tile(1, AsoUiPanel.MarkAndDot), "shuffle", "ui.shuffle", false, nameof(AsoUI._UI_Shuffle));
            p.Key(hides, AsoUI.K_AB, "A-B Loop", Tile(2, AsoUiPanel.MarkAndDot), "ab_loop", null, false, nameof(AsoUI._UI_AB));
            p.ui.keyLabel[layout + AsoUI.K_AB].text = "A\u2013B";
            AsoUiPanel.Look speed = Tile(3, AsoUiPanel.MarkAndDot);
            speed.glyph = "1\u00D7";
            p.Key(pane, AsoUI.K_SPEED, "Speed", speed, null, "ui.speed", false, nameof(AsoUI._UI_Speed));
            p.Key(pane, AsoUI.K_LOCK, "Lock", Tile(4, AsoUiPanel.Dot), "unlock", "ui.open.short", false, nameof(AsoUI._UI_Lock));
            Runtime(p.ui.keyLabel[layout + AsoUI.K_LOCK]);
            p.SpeedBox(pane, 28, 320, 395.2f, 80, 24, 30, 14, 8);

            p.Text(pane, "Only You", 28, 428, 664, 28, 22, 500, AsoUI.PAL_SOFT, 0, "", "ui.onlyyou");
            p.Key(pane, AsoUI.K_MUTE, "Mute", AsoUiPanel.At(28, 462, 84, 72, 34, 14), "volume", null, false, nameof(AsoUI._UI_Mute));
            p.Volume(pane, 138, 462, 474, 72, 10, 36);
            p.Put(AsoUI.T_VOLUME, p.Text(pane, "Volume Value", 622, 462, 70, 72, 26, 500, AsoUI.PAL_TEXT, 2));
            AsoUiPanel.Look Own(int column, int extras)
            {
                return AsoUiPanel.At(28 + column * 224, 546, 216, 80, 30, 14, 20, 15, AsoUI.STYLE_KEY, extras);
            }

            p.Key(pane, AsoUI.K_SUBTITLES, "Subtitles", Own(0, AsoUiPanel.Mark), "subtitles", "ui.subtitles", false, nameof(AsoUI._UI_SubtitleKey));
            p.Key(pane, AsoUI.K_RESYNC, "Resync", Own(1, 0), "resync", "ui.resync", false, nameof(AsoUI._UI_Resync));
            Runtime(p.ui.keyLabel[layout + AsoUI.K_RESYNC]);
            p.Key(pane, AsoUI.K_RELOAD, "Reload", Own(2, 0), "reload", "ui.reload", false, nameof(AsoUI._UI_Reload));
        }

        // Shared pages

        private static void Plain(TextMeshProUGUI text)
        {
            text.richText = false;
        }

        // Under a list: the actions of the selected row, or what follows the queue. Buttons end at the right margin.
        private static void Strips(AsoUiPanel p, RectTransform pane, float y, float w, float h, float pad, float size, float icon, float smallest, float radius, float[] row, float clear, float add, float play, Kit kit)
        {
            RectTransform box = p.Group(pane, "Strip", AsoUI.PG_QUEUE, AsoUI.PG_PLAYLISTS);
            RectTransform actions = AsoUiPanel.Box(box, "Row Actions", 0, y, w, h);
            RectTransform rest = AsoUiPanel.Box(box, "What Follows", 0, y, w, h);
            p.ui.stripRow[Layout(kit)] = actions.gameObject;
            p.ui.stripRest[Layout(kit)] = rest.gameObject;
            actions.gameObject.SetActive(false);

            AsoUiPanel.Look Cell(float x, float width, int style, int extras)
            {
                return AsoUiPanel.At(x, 0, width, h, icon, radius, size, smallest, style, extras);
            }

            string[] names = { "Play Now", "Up", "Down", "Remove" };
            string[] icons = { "play", "up", "down", "remove" };
            string[] keys = { "ui.playnow", "ui.up", "ui.down", "ui.remove" };
            string[] methods = { nameof(AsoUI._UI_RowPlay), nameof(AsoUI._UI_RowUp), nameof(AsoUI._UI_RowDown), nameof(AsoUI._UI_RowRemove) };
            float left = w - pad - 24;
            foreach (float width in row) left -= width;
            for (int i = 0; i < row.Length; i++)
            {
                bool bare = kit.small && i > 0;
                AsoUiPanel.Look look = Cell(left, row[i], AsoUI.STYLE_KEY, AsoUiPanel.Dot);
                if (bare) look.size = 0;
                p.Key(actions, AsoUI.K_ROW_PLAY + i, names[i], look, icons[i], bare ? null : keys[i], !bare && (h < 60 || row[i] > 190), methods[i]);
                left += row[i] + 8;
            }

            float clearX = w - pad - clear - (add > 0 ? add + 8 : 0);
            p.Key(rest, AsoUI.K_CLEAR, "Clear", Cell(clearX, clear, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "clear", "ui.clear", h < 60, nameof(AsoUI._UI_Clear));
            Runtime(p.ui.keyLabel[Layout(kit) * AsoUI.K_COUNT + AsoUI.K_CLEAR]);
            if (add > 0)
            {
                p.Key(rest, AsoUI.K_ADD_LINK, "Add a Link", Cell(clearX + clear + 8, add, AsoUI.STYLE_STRONG, 0), "plus", "ui.addlink", false, nameof(AsoUI._UI_AddLink));
                Runtime(p.ui.keyLabel[Layout(kit) * AsoUI.K_COUNT + AsoUI.K_ADD_LINK]);
            }
            float first = kit.small ? 16 : kit.vr ? 26 : 24;
            float second = kit.small ? 15 : kit.vr ? 22 : 21;
            float a = (float)Math.Round(first * 1.28f);
            float b = (float)Math.Round(second * 1.3f);
            float top = (h - a - b) / 2;
            float room = clearX - pad - 24;
            Plain(p.Put(AsoUI.T_THEN_LIST, p.Text(rest, "Then", pad, top, room, a, first, 500, AsoUI.PAL_TEXT)));
            p.Put(AsoUI.T_THEN_TRACK, p.Text(rest, "Track", pad, top + a, room, b, second, 500, AsoUI.PAL_SOFT));

            RectTransform history = AsoUiPanel.Box(p.Group(pane, "History Strip", AsoUI.PG_HISTORY), "Actions", 0, y, w, h);
            p.Key(history, AsoUI.K_HISTORY_PLAY, "Play Again", Cell(pad, play, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "play", "ui.playagain", h < 60, nameof(AsoUI._UI_HistoryPlay));
            RectTransform tracks = AsoUiPanel.Box(p.Group(pane, "Playlist Strip", AsoUI.PG_PLAYLIST), "Actions", 0, y, w, h);
            p.Key(tracks, AsoUI.K_TRACK_PLAY, "Play Track", Cell(pad, play, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "play", "ui.playnow", h < 60, nameof(AsoUI._UI_TrackPlay));
        }

        private static int Layout(Kit kit)
        {
            return kit.small ? AsoUI.LAYOUT_DESKTOP : kit.vr ? AsoUI.LAYOUT_VR : AsoUI.LAYOUT_MOBILE;
        }

        private static void TracksStrip(AsoUiPanel p, RectTransform pane, float y, float w, float h, float pad, float remove, float add, float size, float icon, float smallest, float radius)
        {
            RectTransform strip = AsoUiPanel.Box(p.Group(pane, "Track Strip", AsoUI.PG_TRACKS), "Actions", 0, y, w, h);
            float x = w - pad - remove - add - 8;
            p.Key(strip, AsoUI.K_SUB_REMOVE, "Remove", AsoUiPanel.At(x, 0, remove, h, icon, radius, size, smallest, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "remove", "ui.remove", h < 60 || remove > 190, nameof(AsoUI._UI_SubRemove));
            p.Key(strip, AsoUI.K_SUB_PAGE, "Add a Subtitle Link", AsoUiPanel.At(x + remove + 8, 0, add, h, icon, radius, size, smallest, AsoUI.STYLE_STRONG), "plus", "ui.sub.title", true, nameof(AsoUI._UI_SubPage));
        }

        private static float Heading(AsoUiPanel p, RectTransform page, float y, float w, float size, Kit kit, bool heading, string key)
        {
            if (!heading) return y;
            p.Text(page, "Heading", kit.pad, y + 10, w - 2 * kit.pad, 30, (float)Math.Round(size * 0.94f), 600, AsoUI.PAL_SOFT, 0, "", key);
            return y + 42;
        }

        private static float ValueWidth(Kit kit)
        {
            return kit.small ? 188 : kit.vr ? 310 : 264;
        }

        private static TextMeshProUGUI Caption(AsoUiPanel p, RectTransform page, float y, float w, float h, float size, Kit kit, string key, float taken)
        {
            return p.Fit(p.Text(page, "Label", kit.pad, y, w - 2 * kit.pad - taken - 12, h, size, 500, AsoUI.PAL_TEXT, 0, "", key), kit.small ? 13 : 19);
        }

        private static float SwitchRow(AsoUiPanel p, RectTransform page, float y, float w, float h, float size, Kit kit, string key, int id, string method)
        {
            float high = kit.small ? 28 : 44;
            p.Switch(page, id, method.Substring(4), kit.pad, y, w - 2 * kit.pad, h, w - 2 * kit.pad - high * 1.75f, high, method);
            p.SwitchLabel(id, Caption(p, page, y, w, h, size, kit, key, high * 1.75f));
            return y + h;
        }

        private static float StepperRow(AsoUiPanel p, RectTransform page, float y, float w, float h, float size, Kit kit, string key, int id, bool arrows, string method)
        {
            float wide = ValueWidth(kit);
            Caption(p, page, y, w, h, size, kit, key, wide);
            p.Stepper(page, id, w - kit.pad - wide, y + h / 2, wide, kit.small ? 36 : kit.vr ? 76 : 60, size, arrows, kit.small ? 20 : 30, method);
            return y + h;
        }

        private static float LinkRow(AsoUiPanel p, RectTransform page, float y, float w, float h, float size, Kit kit, string key, int value, string method)
        {
            float wide = ValueWidth(kit);
            float icon = kit.small ? 20 : 30;
            p.Link(page, -1, method.Substring(4), y, w, h, kit.pad, "chevron_right", icon, 0.1875f, method);
            Caption(p, page, y, w, h, size, kit, key, wide);
            p.Put(value, p.Fit(p.Text(page, "Value", w - kit.pad - wide, y, wide - 32, h, size, 500, AsoUI.PAL_SOFT), 13, 2));
            return y + h;
        }

        private static float General(AsoUiPanel p, RectTransform page, float y, float w, float h, float size, Kit kit, bool heading)
        {
            y = Heading(p, page, y, w, size, kit, heading, "ui.general");
            y = SwitchRow(p, page, y, w, h, size, kit, "ui.set.spatial", AsoUI.W_SPATIAL, nameof(AsoUI._UI_Spatial));
            y = SwitchRow(p, page, y, w, h, size, kit, "ui.set.follow", AsoUI.W_FOLLOW, nameof(AsoUI._UI_Follow));
            y = StepperRow(p, page, y, w, h, size, kit, "ui.set.offset", AsoUI.S_OFFSET, false, "_UI_Offset");
            if (kit.vr) y = StepperRow(p, page, y, w, h, size, kit, "ui.set.remote", AsoUI.S_REMOTE, true, "_UI_Remote");
            return LinkRow(p, page, y, w, h, size, kit, "ui.set.language", AsoUI.T_LANGUAGE, nameof(AsoUI._UI_Language));
        }

        private static float Picture(AsoUiPanel p, RectTransform page, float y, float w, float h, float size, Kit kit, bool heading)
        {
            y = Heading(p, page, y, w, size, kit, heading, "ui.picture");
            y = StepperRow(p, page, y, w, h, size, kit, "ui.set.brightness", AsoUI.S_BRIGHTNESS, false, "_UI_Brightness");
            y = StepperRow(p, page, y, w, h, size, kit, "ui.set.resolution", AsoUI.S_RESOLUTION, true, "_UI_Resolution");
            y = SwitchRow(p, page, y, w, h, size, kit, "ui.set.latency", AsoUI.W_LATENCY, nameof(AsoUI._UI_Latency));
            y = StepperRow(p, page, y, w, h, size, kit, "ui.set.backend", AsoUI.S_BACKEND, true, "_UI_Backend");
            return StepperRow(p, page, y, w, h, size, kit, "ui.set.url", AsoUI.S_URL, true, "_UI_Url");
        }

        private static void Subtitles(AsoUiPanel p, RectTransform page, float y, float w, float h, float size, Kit kit, bool heading)
        {
            y = Heading(p, page, y, w, size, kit, heading, "ui.subtitles");
            y = SwitchRow(p, page, y, w, h, size, kit, "ui.set.subtitles", AsoUI.W_SUBTITLES, nameof(AsoUI._UI_Subtitles));
            y = LinkRow(p, page, y, w, h, size, kit, "ui.set.track", AsoUI.T_TRACK, nameof(AsoUI._UI_Tracks));
            y = StepperRow(p, page, y, w, h, size, kit, "ui.set.size", AsoUI.S_SUB_SIZE, false, "_UI_SubSize");
            y = StepperRow(p, page, y, w, h, size, kit, "ui.set.suboffset", AsoUI.S_SUB_OFFSET, false, "_UI_SubOffset");
            if (kit.vr) y = SwitchRow(p, page, y, w, h, size, kit, "ui.set.attach", AsoUI.W_ATTACH, nameof(AsoUI._UI_Attach));
            y = SwitchRow(p, page, y, w, h, size, kit, "ui.set.hideviewer", AsoUI.W_HIDE_VIEWER, nameof(AsoUI._UI_HideViewer));
            p.Link(page, AsoUI.K_SUB_ROW, "Add a Subtitle Link", y, w, h, kit.pad, "plus", kit.small ? 20 : 30, 0.333f, nameof(AsoUI._UI_SubRow));
            p.Put(AsoUI.T_SUB_LABEL, Caption(p, page, y, w, h, size, kit, "ui.sub.title", 40));
        }

        private static float HostListTop(Kit kit, float top, float row, float buttons, float answered)
        {
            float lines = kit.small ? 4 : 3;
            return top + lines * row + (kit.small ? 6 : 8) + buttons + (kit.small || kit.vr ? 10 : 14) + answered + (kit.small ? 4 : 2);
        }

        private static void Host(AsoUiPanel p, RectTransform page, Kit kit, float w, float y, float h, float key, float wide, float buttons, float answered, float size, float buttonSize,
            float stripY, float stripH, float diagnostics, float stripSize, float stripIcon, float stripSmallest, float stripRadius)
        {
            float pad = kit.pad;
            float floor = kit.small ? 13 : 18;
            float icon = kit.small ? 20 : 30;
            float high = kit.small ? 28 : 44;

            void Line(string label, int step, string method)
            {
                p.Fit(p.Text(page, "Label", pad, y, w - 2 * pad - wide - 12, h, size, 500, AsoUI.PAL_TEXT, 0, "", label), floor);
                p.Stepper(page, step, w - pad - wide, y + h / 2, wide, key, size, true, icon, method);
                y += h;
            }

            void Toggle(string label, int id, string method, float x, float width)
            {
                p.Switch(page, id, method.Substring(4), x, y, width, h, width - high * 1.75f, high, method);
                p.SwitchDot(id);
                p.SwitchLabel(id, p.Fit(p.Text(page, "Label", x, y, width - high * 1.75f - 12, h, size, 500, AsoUI.PAL_TEXT, 0, "", label), floor));
            }

            Line("ui.host.stereo", AsoUI.S_STEREO, "_UI_Stereo");
            float half = (w - 2 * pad - 32) / 2;
            if (kit.small)
            {
                Toggle("ui.host.swap", AsoUI.W_SWAP, nameof(AsoUI._UI_Swap), pad, w - 2 * pad);
                y += h;
                Toggle("ui.host.full", AsoUI.W_FULL, nameof(AsoUI._UI_Full), pad, w - 2 * pad);
            }
            else
            {
                Toggle("ui.host.swap", AsoUI.W_SWAP, nameof(AsoUI._UI_Swap), pad, half);
                Toggle("ui.host.full", AsoUI.W_FULL, nameof(AsoUI._UI_Full), pad + half + 32, half);
            }
            y += h;
            Line("ui.host.projection", AsoUI.S_PROJECTION, "_UI_Projection");
            y += kit.small ? 6 : 8;

            float cell = (w - 2 * pad - 8) / 2;
            float buttonIcon = kit.small ? 22 : 32;
            float buttonFloor = kit.small ? 13 : 17;
            p.Key(page, AsoUI.K_RELOAD_ALL, "Reload For All", AsoUiPanel.At(pad, y, cell, buttons, buttonIcon, 12, buttonSize, buttonFloor, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "reload_all", "ui.host.reload", true, nameof(AsoUI._UI_ReloadAll));
            p.Key(page, AsoUI.K_ROLL_CALL, "Roll Call", AsoUiPanel.At(pad + cell + 8, y, cell, buttons, buttonIcon, 12, buttonSize, buttonFloor, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "roll_call", "ui.host.roll", true, nameof(AsoUI._UI_RollCall));
            y += buttons + (kit.small || kit.vr ? 10 : 14);
            p.Put(AsoUI.T_ANSWERED, p.Text(page, "Answered", pad, y, w - 2 * pad, answered, kit.small ? 16 : 22, 600, AsoUI.PAL_SOFT));

            RectTransform strip = AsoUiPanel.Box(page, "Strip", 0, stripY, w, stripH);
            float grant = w - 2 * pad - 8 - diagnostics;
            p.Key(strip, AsoUI.K_GRANT, "Grant", AsoUiPanel.At(pad, 0, grant, stripH, stripIcon, stripRadius, stripSize, stripSmallest, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "grant", "ui.host.pick", true, nameof(AsoUI._UI_Grant));
            Runtime(p.ui.keyLabel[Layout(kit) * AsoUI.K_COUNT + AsoUI.K_GRANT]);
            p.Key(strip, AsoUI.K_DIAGNOSTICS, "Diagnostics", AsoUiPanel.At(pad + grant + 8, 0, diagnostics, stripH, stripIcon, stripRadius, stripSize, stripSmallest, AsoUI.STYLE_KEY, AsoUiPanel.Mark), "diagnostics", "ui.host.diagnostics", true, nameof(AsoUI._UI_Diagnostics));
        }

        private static void AddLink(AsoUiPanel p, RectTransform page, float w)
        {
            const float pad = 28;
            const float y = 118;
            int layout = w > 750 ? AsoUI.LAYOUT_VR : AsoUI.LAYOUT_MOBILE;
            p.Text(page, "Link Label", pad, y, w - 2 * pad, 40, 24, 500, AsoUI.PAL_SOFT, 0, "", "ui.link.main");
            p.Field(page, AsoUI.F_MAIN, "Link", pad, y + 44, w - 2 * pad, 84, 16, 26, "link", 32, 18, 26, 18, null, nameof(AsoUI._UI_FocusMain));
            RectTransform error = AsoUiPanel.Box(page, "Link Error", 0, 0, 0, 0);
            p.Put(AsoUI.T_LINK_ERROR, p.Notice(error, "Error", pad + 8, y + 138, w - 2 * pad - 8, 44, "warning", 30, 12, 24, 19, AsoUI.PAL_WARN, out _));
            p.ui.linkErrorBox[layout] = error.gameObject;
            error.gameObject.SetActive(false);
            p.Text(page, "Alternate Label", pad, y + 200, w - 2 * pad, 40, 24, 500, AsoUI.PAL_SOFT, 0, "", "ui.link.alt");
            p.Field(page, AsoUI.F_ALTERNATE, "Alternate Link", pad, y + 244, w - 2 * pad, 84, 16, 26, "link_alternate", 32, 18, 26, 18, null, nameof(AsoUI._UI_FocusAlternate));
            p.Switch(page, AsoUI.W_LIVE, "Live", pad, y + 352, 496, 84, 0, 44, nameof(AsoUI._UI_LinkLive));
            p.SwitchLabel(AsoUI.W_LIVE, p.Text(page, "Live Label", pad + 96, y + 352, 400, 84, 26, 500, AsoUI.PAL_TEXT, 0, "", "ui.live"));
            float cell = (w - 2 * pad - 8) / 2;
            p.Key(page, AsoUI.K_LINK_PLAY, "Play Now", AsoUiPanel.At(pad, y + 460, cell, 88, 32, 16, 25, 18, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "play", "ui.playnow", true, nameof(AsoUI._UI_LinkPlay));
            p.Key(page, AsoUI.K_LINK_ADD, "Add", AsoUiPanel.At(pad + cell + 8, y + 460, cell, 88, 32, 16, 25, 18, AsoUI.STYLE_STRONG, AsoUiPanel.Dot), "plus", "ui.add", true, nameof(AsoUI._UI_LinkAdd));
            Runtime(p.ui.keyLabel[layout * AsoUI.K_COUNT + AsoUI.K_LINK_ADD]);
        }

        private static void AddSubtitle(AsoUiPanel p, RectTransform page, float w, Kit kit)
        {
            float pad = kit.pad;
            bool small = kit.small;
            int layout = Layout(kit);
            float y = small ? 72 : 104;
            float label = small ? 28 : 40;
            float field = small ? 48 : 84;
            float row = small ? 49 : 96;
            float button = small ? 48 : 88;
            float size = small ? 17 : 26;
            float soft = small ? 16 : 24;
            p.Text(page, "Link Label", pad, y, w - 2 * pad, label, soft, 500, AsoUI.PAL_SOFT, 0, "", "ui.sub.link");
            y += label + 4;
            p.Field(page, AsoUI.F_SUBTITLE, "Subtitle Link", pad, y, w - 2 * pad, field, small ? 12 : 16, small ? 14 : 26, "link", small ? 20 : 32, small ? 12 : 18, size, small ? 13 : 18, null, nameof(AsoUI._UI_FocusSubtitle));
            y += field + (small ? 8 : 12);
            float wide = small ? 212 : 360;
            p.Put(AsoUI.T_SUB_LANGUAGE, p.Fit(p.Text(page, "Language", pad, y, w - 2 * pad - wide - 12, row, size, 500, AsoUI.PAL_TEXT, 0, "", "ui.set.language"), small ? 13 : 18));
            p.Stepper(page, AsoUI.S_SUB_LANGUAGE, w - pad - wide, y + row / 2, wide, small ? 36 : kit.vr ? 76 : 60, size, true, small ? 20 : 30, "_UI_SubLanguage");
            y += row + (small ? 8 : 12);
            float notice = small ? 24 : 40;
            p.Put(AsoUI.T_SUB_NOTICE, p.Notice(page, "Notice", pad, y, w - 2 * pad, notice, "check", small ? 20 : 30, small ? 8 : 12, soft, small ? 13 : 18, AsoUI.PAL_SOFT, out Image icon));
            p.ui.noticeIcon[layout] = icon;
            y += notice + (small ? 16 : 24);
            float cell = small ? 196 : (w - 2 * pad - 8) / 2;
            p.Key(page, AsoUI.K_SUB_ADD, "Add Subtitles", AsoUiPanel.At(pad, y, cell, button, small ? 20 : 32, small ? 12 : 16, small ? 16 : 25, small ? 13 : 18, AsoUI.STYLE_STRONG, AsoUiPanel.Dot), "plus", "ui.sub.submit", true, nameof(AsoUI._UI_SubAdd));
            Runtime(p.ui.keyLabel[layout * AsoUI.K_COUNT + AsoUI.K_SUB_ADD]);
            p.Put(AsoUI.T_SUB_USED, p.Fit(p.Text(page, "Used", pad + cell + 16, y, w - 2 * pad - cell - 16, button, soft, 500, AsoUI.PAL_SOFT), small ? 13 : 18));
        }

        // The hand-held remote. Its origin is the middle of the face.
        private static GameObject Remote()
        {
            GameObject root = new GameObject("Remote");
            Rigidbody body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            BoxCollider grip = root.AddComponent<BoxCollider>();
            grip.isTrigger = true;
            grip.size = new Vector3(0.12f, 0.2f, 0.016f);
            grip.center = new Vector3(0, 0, 0.009f);
            VRCPickup pickup = root.AddComponent<VRCPickup>();
            pickup.AutoHold = VRC_Pickup.AutoHoldMode.No;
            pickup.orientation = VRC_Pickup.PickupOrientation.Any;
            pickup.proximity = 0.6f;
            pickup.pickupable = false;

            AsoUiPanel p = new AsoUiPanel(root, 1);
            p.Begin(0);
            GameObject shown = Child(root, "Shown", Vector3.zero);
            RectTransform canvas = Surface(shown, "Panel", 240, 316, RemoteScale, new Vector3(-120, 200, 0) * RemoteScale);
            RectTransform face = Pane(p, canvas, "Face", 0, 0, 240, 316, AsoUI.PAL_PANEL, 24, "round_top");
            // Not a part of the keys: the laser has to reach the pickup behind it.
            RectTransform strip = Sheet(shown, "Grip", 240, 84, RemoteScale, new Vector3(-120, -116, 0) * RemoteScale);
            p.Shape(strip, "Pane", 0, 0, 240, 84, AsoUI.PAL_PANE, 24, "round_bottom");
            p.PutPlain(AsoUI.T_TITLE, p.Text(face, "Title", 16, 14, 208, 28, 19, 600, AsoUI.PAL_TEXT));
            RectTransform clock = Clock(face, 66);
            p.Put(AsoUI.T_TIMES, p.Text(clock, "Time", 16, 40, 208, 24, 16, 500, AsoUI.PAL_SOFT));
            p.Bank(face, 16, 76, 76, new float[] { 62, 80, 62 }, 30, 12);
            p.Key(face, AsoUI.K_MUTE, "Mute", AsoUiPanel.At(16, 164, 64, 64, 28, 12), "volume", null, false, nameof(AsoUI._UI_Mute));
            p.Key(face, AsoUI.K_VOLUME_DOWN, "Quieter", AsoUiPanel.At(88, 164, 64, 64, 26, 12), "minus", null, false, nameof(AsoUI._UI_VolumeDown));
            p.Key(face, AsoUI.K_VOLUME_UP, "Louder", AsoUiPanel.At(160, 164, 64, 64, 26, 12), "plus", null, false, nameof(AsoUI._UI_VolumeUp));
            p.Key(face, AsoUI.K_SUBTITLES, "Subtitles", AsoUiPanel.At(16, 236, 64, 64, 28, 12, 0, 0, AsoUI.STYLE_KEY, AsoUiPanel.Mark), "subtitles", null, false, nameof(AsoUI._UI_SubtitleKey));
            p.Key(face, AsoUI.K_RESYNC, "Resync", AsoUiPanel.At(88, 236, 64, 64, 28, 12), "resync", null, false, nameof(AsoUI._UI_Resync));
            p.Key(face, AsoUI.K_RELOAD, "Reload", AsoUiPanel.At(160, 236, 64, 64, 28, 12), "reload", null, false, nameof(AsoUI._UI_Reload));
            p.End();
            p.ui.handheld = true;
            p.ui.pickup = pickup;
            p.ui.vrRoot = shown;
            shown.SetActive(false);
            p.Finish();
            return root;
        }
    }
}
