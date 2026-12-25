// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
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
    public static class AsoUiBuilder
    {
        public const string ControlsPath = AsoAssets.Pkg + "/Runtime/Prefabs/Parts/Controls.prefab";
        public const string RemotePath = AsoAssets.Pkg + "/Runtime/Prefabs/Parts/Remote.prefab";
        public const string OverlayMaterialPath = AsoAssets.Pkg + "/Runtime/Materials/asoyon Overlay.mat";

        // Metres for one canvas unit. The bar is as wide as the packaged screen.
        public const float DesktopScale = AsoPrefabBuilder.PackagedScreenWidth / ScreenWidth;
        public const float VrScale = 0.001f;
        public const float RemoteScale = 0.0005f;

        private const float ScreenWidth = 1376;
        private const float ScreenHeight = 774;
        private const float ScreenGap = 14;
        private const float SideGap = 16;
        private const float SideHeight = 988;
        public const int OverlayOrder = 32000;

        private static readonly int[] ListPages = { AsoUI.PG_QUEUE, AsoUI.PG_PLAYLISTS, AsoUI.PG_HISTORY, AsoUI.PG_PLAYLIST };
        private static readonly int[] TabPages = { AsoUI.PG_QUEUE, AsoUI.PG_PLAYLISTS, AsoUI.PG_HISTORY };
        private static readonly string[] TabKeys = { "ui.queue", "ui.playlists", "ui.history" };
        private static readonly int[] PickPages = { AsoUI.PG_LANGUAGE, AsoUI.PG_TRACKS, AsoUI.PG_HOST };

        // size: labels of settings. soft: second lines and words in wide keys. tile, icon: keys. row: a setting. wide, high: its control.
        private struct Kit
        {
            public int layout;
            public float pad, size, soft, tile, icon, row, wide, high;
            public bool small, vr;
        }

        private static readonly Kit Desktop = new Kit { layout = AsoUI.LAYOUT_DESKTOP, pad = 24, size = 18, soft = 16, tile = 16, icon = 20, row = 47, wide = 212, high = 36, small = true };
        private static readonly Kit Vr = new Kit { layout = AsoUI.LAYOUT_VR, pad = 28, size = 28, soft = 24, tile = 22, icon = 32, row = 96, wide = 360, high = 76, vr = true };
        private static readonly Kit Phone = new Kit { layout = AsoUI.LAYOUT_MOBILE, pad = 28, size = 26, soft = 22, tile = 20, icon = 30, row = 71, wide = 330, high = 60 };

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
            RectTransform both = Pane(p, panel, "Pane", 1440, 960, 32);
            VrLeft(p, AsoUiPanel.Box(both, "Left", 0, 0, 640, 960));
            VrRight(p, AsoUiPanel.Box(both, "Right", 632, 0, 800, 960));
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

            AsoOverlay overlay = OverlayPart(p, root);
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

        private static AsoOverlay OverlayPart(AsoUiPanel p, GameObject root)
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
            renderer.sortingOrder = OverlayOrder;
            picture.SetActive(false);
            GameObject subtitles = Child(host, "Subtitles", Vector3.zero);
            subtitles.SetActive(false);
            AsoPrefabBuilder.ViewLines(subtitles.transform);
            overlay.ui = p.ui;
            overlay.line = OverlayLine(p, subtitles);
            overlay.picture = renderer;
            overlay.subtitles = subtitles.transform;
            overlay.radius = 10f;
            overlay.screens = new Transform[0];
            UdonSharpEditorUtility.CopyProxyToUdon(overlay);
            return overlay;
        }

        // Laid out and drawn like the subtitles, so that it stays readable on any picture.
        private static TextMeshProUGUI OverlayLine(AsoUiPanel p, GameObject subtitles)
        {
            const float w = AsoSubtitleAssets.Width;
            const float h = AsoSubtitleAssets.Height;
            RectTransform sheet = Sheet(subtitles, "Messages", w, h, 1f / h, new Vector3(-w / 2, h / 2, 0) / h);
            sheet.GetComponent<Canvas>().sortingOrder = OverlayOrder + 1;
            TextMeshProUGUI line = p.Text(sheet, "Line", 96, 48, w - 192, 56, 36, 600, AsoUI.PAL_TEXT, 1);
            line.fontSharedMaterial = AsoUiAssets.Load<Material>(AsoSubtitleAssets.MaterialPath);
            p.PaintFixed(line, AsoSubtitleAssets.Face);
            line.extraPadding = true;
            line.gameObject.SetActive(false);
            return line;
        }

        private static GameObject Child(GameObject parent, string name, Vector3 position)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            child.transform.localPosition = position;
            return child;
        }

        // The origin is the top left corner.
        private static RectTransform Surface(GameObject parent, string name, float w, float h, float scale, Vector3 position)
        {
            RectTransform rect = Sheet(parent, name, w, h, scale, position);
            rect.gameObject.AddComponent<GraphicRaycaster>();
            // Without a collider the SDK adds a solid box, which blocks players.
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

        private static RectTransform Pane(AsoUiPanel p, Transform parent, string name, float w, float h, float radius, float y = 0, string shape = "round")
        {
            return p.Shape(parent, name, 0, y, w, h, AsoUI.PAL_PANEL, radius, shape, true).rectTransform;
        }

        // Its own canvas, so that the clock does not rebuild the rest of the panel every second.
        private static RectTransform Clock(RectTransform parent, float h)
        {
            RectTransform clock = AsoUiPanel.Box(parent, "Clock", 0, 0, parent.sizeDelta.x, h);
            AsoUiPanel.OwnCanvas(clock, true);
            return clock;
        }

        private static void DesktopBar(AsoUiPanel p, RectTransform canvas)
        {
            AsoUI ui = p.ui;
            RectTransform bar = Pane(p, canvas, "Bar", ScreenWidth, 200, 20);
            p.PutPlain(AsoUI.T_TITLE, p.Text(bar, "Title", 24, 20, 620, 40, 28, 600, AsoUI.PAL_TEXT));
            Offer(p, bar, AsoUI.LAYOUT_DESKTOP, AsoUiPanel.At(484, 20, 160, 40, 0, 16, 13));
            ui.statusRoom = 440;
            ui.statusWholeRoom = 696;
            p.Status(bar, 656, 20, ui.statusRoom, 40, 16, 13, 2, 22, 8);
            AsoUiPanel.Look look = AsoUiPanel.At(1120, 14, 232, 52, 20, 16, 13, AsoUI.STYLE_KEY, AsoUiPanel.Dot);
            look.box = new Rect(0, 6, 232, 40);
            AsoUiPanel.Written(p.Key(bar, AsoUI.K_LOCK, "Lock", look, "unlock", "ui.open", true, nameof(AsoUI._UI_Lock)));
            RectTransform told = AsoUiPanel.Box(bar, "Lock Word", 1120, 20, 232, 40);
            ui.lockWord = p.Notice(told, "Word", 0, 0, 232, 40, "unlock", 20, 8, 16, 500, 13, AsoUI.PAL_SOFT, 2, out ui.lockIcon);
            ui.lockTold = told.gameObject;

            RectTransform clock = Clock(bar, 120);
            p.Put(AsoUI.T_ELAPSED, p.Text(clock, "Elapsed", 24, 72, 96, 44, 22, 600, AsoUI.PAL_TEXT));
            p.Put(AsoUI.T_DURATION, p.Text(clock, "Duration", 1262, 72, 90, 44, 22, 500, AsoUI.PAL_SOFT, 2));
            p.Live(clock, 1352, 72, 90, 44, 18);
            p.Seek(clock, 128, 72, 1124, 44, 8, new Vector2(6, 24), 16);
            ui.seekSpare = new Vector2(104, 100);

            const float y = 126;
            const float h = 52;
            p.Bank(bar, 24, y, h, new float[] { 56, 80, 56 }, 24, 64);
            p.Stop(bar, 224, y, 56, h, 24, 0);

            Button Cell(Transform tray, int k, string name, float x, string icon, int extras, string method, string tip)
            {
                Button button = p.Key(tray, k, name, AsoUiPanel.In(x, 0, 48, h, 24, 0, 0, extras), icon, null, false, method);
                p.Tip(button, tip);
                return button;
            }

            RectTransform modes = p.Tray(bar, "Modes", 296, y, 200, h);
            Cell(modes, AsoUI.K_REPEAT, "Repeat", 56, "repeat_all", AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_Repeat), nameof(AsoUI._UI_TipRepeat));
            Cell(modes, AsoUI.K_SHUFFLE, "Shuffle", 104, "shuffle", AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_Shuffle), nameof(AsoUI._UI_TipShuffle));
            AsoUiPanel.Look loop = AsoUiPanel.In(152, 0, 48, h, 0, 0, 0, AsoUiPanel.MarkAndDot);
            loop.glyph = "A\u2013B";
            loop.glyphSize = 16;
            p.Tip(p.Key(modes, AsoUI.K_AB, "A-B Loop", loop, null, null, false, nameof(AsoUI._UI_AB)), nameof(AsoUI._UI_TipAB));
            RectTransform open = p.Tray(bar, "Speed Open", 296, y, 240, h);
            p.SpeedCells(open, 72, h, new float[] { 48, 48, 72 }, 20, 16);
            p.SpeedSwap(open.gameObject, modes.gameObject);
            AsoUiPanel.Look speed = AsoUiPanel.In(296, y, 56, h, 0, 0, 0, AsoUiPanel.MarkAndDot);
            speed.glyph = "1\u00D7";
            speed.glyphSize = 18;
            p.Tip(p.Key(bar, AsoUI.K_SPEED, "Speed", speed, null, null, false, nameof(AsoUI._UI_Speed)), nameof(AsoUI._UI_TipSpeed));
            p.Stretch(AsoUI.K_SPEED);
            ui.speedWidths = new Vector2(56, 72);

            p.Fit(p.Text(bar, "Only You", 556, y, 112, h, 16, 600, AsoUI.PAL_SOFT, 0, "", "ui.onlyyou"), 12, 2);
            p.Tip(p.Key(bar, AsoUI.K_MUTE, "Mute", AsoUiPanel.At(680, y, 44, h, 26), "volume", null, false, nameof(AsoUI._UI_Mute)), nameof(AsoUI._UI_TipMute));
            p.Volume(bar, 740, y, 148, h, 6, 18);
            p.Put(AsoUI.T_VOLUME, p.Text(bar, "Volume Value", 896, y, 40, h, 18, 600, AsoUI.PAL_TEXT, 2));

            RectTransform own = p.Tray(bar, "Own", 952, y, 240, h);
            Cell(own, AsoUI.K_SUBTITLES, "Subtitles", 0, "subtitles", AsoUiPanel.Mark, nameof(AsoUI._UI_SubtitleKey), nameof(AsoUI._UI_TipSubtitles));
            AsoUiPanel.Written(p.Key(own, AsoUI.K_RESYNC, "Resync", AsoUiPanel.In(48, 0, 144, h, 24, 16, 12), "resync", "ui.resync", true, nameof(AsoUI._UI_Resync)));
            Cell(own, AsoUI.K_RELOAD, "Reload", 192, "reload", 0, nameof(AsoUI._UI_Reload), nameof(AsoUI._UI_TipReload));
            RectTransform view = p.Tray(bar, "View", 1208, y, 144, h);
            Cell(view, AsoUI.K_SETTINGS, "Settings", 0, "settings", AsoUiPanel.Mark, nameof(AsoUI._UI_Settings), nameof(AsoUI._UI_TipSettings));
            Cell(view, AsoUI.K_FULLSCREEN, "Fullscreen", 48, "fullscreen", 0, nameof(AsoUI._UI_Fullscreen), nameof(AsoUI._UI_TipFullscreen));
            Cell(view, AsoUI.K_LIST, "List", 96, "queue", AsoUiPanel.Mark, nameof(AsoUI._UI_List), nameof(AsoUI._UI_TipList));

            RectTransform tip = p.Shape(canvas, "Hover Label", 0, y - 36, 80, 32, AsoUI.PAL_SEL, 8).rectTransform;
            tip.pivot = new Vector2(0.5f, 1f);
            // Above the clock, which has a canvas of its own.
            AsoUiPanel.OwnCanvas(tip, false);
            TextMeshProUGUI label = p.Text(tip, "Label", 0, 0, 80, 32, 16, 500, AsoUI.PAL_TEXT, 1);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.overflowMode = TextOverflowModes.Overflow;
            p.Put(AsoUI.T_TIP, label);
            ui.tip = tip;
            tip.gameObject.SetActive(false);
        }

        private static void Offer(AsoUiPanel p, RectTransform parent, int layout, AsoUiPanel.Look look)
        {
            Button key = p.Key(parent, -1, "Offered Language", look, null, null, true, nameof(AsoUI._UI_OfferedLanguage));
            p.ui.offerKey[layout] = (RectTransform)key.transform;
            p.ui.offerLabel[layout] = key.GetComponentInChildren<TextMeshProUGUI>(true);
            key.gameObject.SetActive(false);
        }

        private static void DesktopSide(AsoUiPanel p, RectTransform canvas)
        {
            const float w = 448;
            RectTransform pane = Pane(p, canvas, "Pane", w, SideHeight, 20);

            RectTransform tabs = p.Group(pane, "Tabs", TabPages);
            p.Tabs(tabs, AsoUI.TABS_LIST, 24, 0, 64, 400, 18, 32, 13, TabPages, TabKeys);
            RectTransform head = p.Group(pane, "Playlist", AsoUI.PG_PLAYLIST);
            p.PutPlain(AsoUI.T_LIST_NAME, p.Header(head, 48, 8, 56, w, 22, 16));
            AsoUiPanel.RowLook look = new AsoUiPanel.RowLook { pad = 24, number = 32, size = 18, sub = 16, failed = 70, status = 64, gap = 6 };
            p.Pool(pane, AsoUI.POOL_LIST, 64, w, 60, 13, 13, look, ListPages);
            Search(p, pane, 64, w, 60, 48, Desktop);
            p.ui.strips = Strips(p, pane, 856, w, 44, Desktop, 124);
            DesktopForm(p, p.Group(pane, "Link", ListPages));
            p.ui.linkShape = new float[] { 13, 856, 916, 11, 732, 800, 10, 712, 776 };

            RectTransform pageTabs = p.Group(pane, "Settings Tabs", AsoUI.PG_GENERAL, AsoUI.PG_HOST);
            p.Tabs(pageTabs, AsoUI.TABS_SETTINGS, 24, 0, 64, 400, 18, 32, 15, new[] { AsoUI.PG_GENERAL, AsoUI.PG_HOST }, new[] { "ui.settings", "ui.host" });
            RectTransform general = p.Group(pane, "General", AsoUI.PG_GENERAL);
            float y = General(p, general, Heading(p, general, 64, w, "ui.general"), w, Desktop);
            y = Picture(p, general, Heading(p, general, y, w, "ui.picture"), w, Desktop);
            y = Subtitles(p, general, Heading(p, general, y, w, "ui.subtitles"), w, Desktop);
            CurrentLink(p, general, y, w);

            float list = Host(p, p.Group(pane, "Host", AsoUI.PG_HOST), Desktop, w, 64, 49, 48, 30, 928, 44, 136);
            RectTransform pages = p.Group(pane, "Page", AsoUI.PG_LANGUAGE, AsoUI.PG_TRACKS, AsoUI.PG_ADD_SUBTITLE);
            p.Put(AsoUI.T_PAGE_TITLE, p.Header(pages, 48, 8, 56, w, 22, 0));
            p.Pool(pane, AsoUI.POOL_PICK, 64, w, 60, 15, 15, look, PickPages);
            p.Pick(AsoUI.PICK_LANGUAGE, 64, 60, 15, 18, 16);
            p.Pick(AsoUI.PICK_TRACKS, 64, 60, 14, 18, 16);
            p.Pick(AsoUI.PICK_PLAYERS, list, 54, 10, 18, 16);
            TracksStrip(p, pane, 920, w, 44, 136, Desktop);
            AddSubtitle(p, p.Group(pane, "Add Subtitle", AsoUI.PG_ADD_SUBTITLE), w, Desktop);
        }

        // At rest one field. With a link in it the rest of the form opens above the lower edge.
        private static void DesktopForm(AsoUiPanel p, RectTransform page)
        {
            AsoUI ui = p.ui;
            p.Field(page, AsoUI.F_MAIN, "Link", 24, 916, 400, 48, "link", 16, 13, "ui.link.paste", nameof(AsoUI._UI_FocusMain));
            RectTransform error = AsoUiPanel.Box(page, "Link Error", 24, 825, 400, 28);
            p.Put(AsoUI.T_LINK_ERROR, p.Notice(error, "Error", 0, 0, 400, 28, "warning", 20, 8, 16, 600, 13, AsoUI.PAL_WARN, 0, out _));
            ui.linkErrorBox[AsoUI.LAYOUT_DESKTOP] = error.gameObject;
            error.gameObject.SetActive(false);

            RectTransform rest = AsoUiPanel.Box(page, "Rest", 0, 856, 448, 108);
            p.Field(rest, AsoUI.F_ALTERNATE, "Alternate Link", 24, 0, 400, 48, "link_alternate", 16, 13, "ui.link.alt.phones", nameof(AsoUI._UI_FocusAlternate));
            p.Switch(rest, AsoUI.W_LIVE, "Live", 24, 62, 128, 44, 0, 28, nameof(AsoUI._UI_LinkLive));
            p.SwitchLabel(AsoUI.W_LIVE, p.Fit(p.Text(rest, "Live Label", 85, 62, 67, 44, 16, 500, AsoUI.PAL_TEXT, 0, "", "ui.live"), 12));
            p.Key(rest, AsoUI.K_LINK_PLAY, "Play Now", AsoUiPanel.At(152, 60, 124, 48, 20, 16, 13, AsoUI.STYLE_KEY, AsoUiPanel.Dot), null, "ui.playnow", true, nameof(AsoUI._UI_LinkPlay));
            AsoUiPanel.Written(p.Key(rest, AsoUI.K_LINK_ADD, "Add", AsoUiPanel.At(284, 60, 140, 48, 20, 16, 13, AsoUI.STYLE_STRONG, AsoUiPanel.Dot), null, "ui.add", true, nameof(AsoUI._UI_LinkAdd)));
            ui.linkRest = rest.gameObject;
            rest.gameObject.SetActive(false);
        }

        private static void VrLeft(AsoUiPanel p, RectTransform pane)
        {
            const float third = 568f / 3;
            const float h = 88;
            p.PutPlain(AsoUI.T_TITLE, p.TwoLines(pane, "Title", 36, 32, 568, 38, 46, 600, AsoUI.PAL_TEXT));
            p.StatusLong(pane, 49, 147, 28, 76, 131, 532, 24, 32);
            p.Put(AsoUI.T_STATUS, p.Fit(p.Text(pane, "Status", 36, 130, 568, 34, 24, 500, AsoUI.PAL_SOFT), 18));
            RectTransform clock = Clock(pane, 344);
            p.Seek(clock, 36, 234, 568, 68, 12, new Vector2(8, 36), 24);
            p.Put(AsoUI.T_ELAPSED, p.Text(clock, "Elapsed", 36, 294, 250, 44, 32, 600, AsoUI.PAL_TEXT));
            p.Put(AsoUI.T_DURATION, p.Text(clock, "Duration", 404, 294, 200, 44, 32, 500, AsoUI.PAL_SOFT, 2));
            p.Live(clock, 604, 294, 160, 44, 26);
            p.Bank(pane, 36, 364, 108, new float[] { 84, 84, 128, 84, 84 }, 44, 112);
            p.Stop(pane, 508, 364, 96, 108, 44, 2);

            Button Cell(Transform tray, int k, string name, int column, string icon, string key, int extras, string method)
            {
                return p.Key(tray, k, name, AsoUiPanel.In(column * third, 0, third, h, 32, 22, 17, extras), icon, key, false, method);
            }

            p.Fit(p.Text(pane, "Only You", 36, 500, 568, 32, 24, 600, AsoUI.PAL_SOFT, 0, "", "ui.onlyyou"), 18);
            Offer(p, pane, AsoUI.LAYOUT_VR, AsoUiPanel.At(364, 480, 240, 52, 0, 24, 18));
            p.Key(pane, AsoUI.K_MUTE, "Mute", AsoUiPanel.At(36, 540, 88, 76, 36), "volume", null, false, nameof(AsoUI._UI_Mute));
            p.Volume(pane, 148, 540, 388, 76, 8, 28);
            p.Put(AsoUI.T_VOLUME, p.Text(pane, "Volume Value", 544, 540, 60, 76, 28, 600, AsoUI.PAL_TEXT, 2));
            RectTransform own = p.Tray(pane, "Own", 36, 624, 568, h);
            Cell(own, AsoUI.K_SUBTITLES, "Subtitles", 0, "subtitles", "ui.subtitles", AsoUiPanel.Mark, nameof(AsoUI._UI_SubtitleKey));
            AsoUiPanel.Written(Cell(own, AsoUI.K_RESYNC, "Resync", 1, "resync", "ui.resync", 0, nameof(AsoUI._UI_Resync)));
            Cell(own, AsoUI.K_RELOAD, "Reload", 2, "reload", "ui.reload", 0, nameof(AsoUI._UI_Reload));

            RectTransform modes = p.Tray(pane, "Modes", 36, 740, 568, h);
            AsoUiPanel.Written(Cell(modes, AsoUI.K_REPEAT, "Repeat", 0, "repeat_all", "ui.repeat", AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_Repeat)));
            Cell(modes, AsoUI.K_SHUFFLE, "Shuffle", 1, "shuffle", "ui.shuffle", AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_Shuffle));
            Cell(modes, AsoUI.K_AB, "A-B Loop", 2, "ab_loop", "ui.ab", AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_AB));
            AsoUiPanel.Look speed = AsoUiPanel.In(0, 0, 184, h, 32, 22, 17, AsoUiPanel.MarkAndDot);
            speed.glyph = "1\u00D7";
            p.Key(p.Tray(pane, "Speed Tray", 36, 836, 184, h), AsoUI.K_SPEED, "Speed", speed, null, "ui.speed", false, nameof(AsoUI._UI_Speed));
            Button key = AsoUiPanel.Written(p.Key(pane, AsoUI.K_LOCK, "Lock", AsoUiPanel.At(228, 836, 376, h, 32, 22, 18, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "unlock", "ui.open", true, nameof(AsoUI._UI_Lock)));
            RectTransform open = p.Tray(pane, "Speed Open", 228, 836, 376, h);
            p.SpeedCells(open, 0, h, new float[] { 112, 112, 152 }, 32, 28);
            p.SpeedSwap(open.gameObject, key.gameObject);
        }

        private static void VrRight(AsoUiPanel p, RectTransform pane)
        {
            const float w = 800;
            RectTransform tabs = p.Group(pane, "Tabs", TabPages);
            p.Tabs(tabs, AsoUI.TABS_LIST, 28, 14, 88, 640, 28, 40, 20, TabPages, TabKeys);
            p.Edge(p.Group(pane, "Gear", ListPages), AsoUI.K_SETTINGS, "Settings", 718, 18, 80, 80, 36, 40.5f, "settings", nameof(AsoUI._UI_Settings));
            RectTransform head = p.Group(pane, "Playlist", AsoUI.PG_PLAYLIST);
            p.PutPlain(AsoUI.T_LIST_NAME, p.Header(head, 80, 18, 76, w - 90, 32, 24));
            AsoUiPanel.RowLook look = new AsoUiPanel.RowLook { pad = 28, number = 48, size = 28, sub = 24, failed = 88, status = 110, gap = 10 };
            p.Pool(pane, AsoUI.POOL_LIST, 112, w, 86, 7, 7, look, ListPages);
            Search(p, pane, 112, w, 86, 72, Vr);
            Strips(p, pane, 740, w, 88, Vr, 180);
            AddLinkKey(p, pane, 836, w, 88, Vr);

            int[] settings = { AsoUI.PG_GENERAL, AsoUI.PG_PICTURE, AsoUI.PG_SUBTITLES, AsoUI.PG_HOST };
            RectTransform pageTabs = p.Group(pane, "Settings Tabs", settings);
            p.Tabs(pageTabs, AsoUI.TABS_SETTINGS, 28, 14, 88, 640, 28, 40, 18, settings, new[] { "ui.general", "ui.picture", "ui.subtitles", "ui.host" });
            p.Edge(pageTabs, -1, "Close", 718, 18, 80, 80, 36, 43.5f, "remove", nameof(AsoUI._UI_Close));
            General(p, p.Group(pane, "General", AsoUI.PG_GENERAL), 120, w, Vr);
            Picture(p, p.Group(pane, "Picture", AsoUI.PG_PICTURE), 120, w, Vr);
            Subtitles(p, p.Group(pane, "Subtitles", AsoUI.PG_SUBTITLES), 120, w, Vr);
            float list = Host(p, p.Group(pane, "Host", AsoUI.PG_HOST), Vr, w, 112, 68, 80, 28, 836, 88, 244);

            RectTransform pages = p.Group(pane, "Page", AsoUI.PG_LANGUAGE, AsoUI.PG_TRACKS, AsoUI.PG_ADD_SUBTITLE, AsoUI.PG_ADD_LINK);
            p.Put(AsoUI.T_PAGE_TITLE, p.Header(pages, 80, 14, 76, w, 32, 0));
            p.Pool(pane, AsoUI.POOL_PICK, 112, w, 86, 9, 9, look, PickPages);
            p.Pick(AsoUI.PICK_LANGUAGE, 112, 86, 9, 28, 24);
            p.Pick(AsoUI.PICK_TRACKS, 112, 86, 8, 28, 24);
            p.Pick(AsoUI.PICK_PLAYERS, list, 84, 4, 28, 24);
            TracksStrip(p, pane, 836, w, 88, 232, Vr);
            AddLink(p, p.Group(pane, "Add Link", AsoUI.PG_ADD_LINK), w, Vr);
            AddSubtitle(p, p.Group(pane, "Add Subtitle", AsoUI.PG_ADD_SUBTITLE), w, Vr);
        }

        private static void PhoneColumn(AsoUiPanel p, RectTransform canvas)
        {
            const float w = 720;
            RectTransform main = p.Group(canvas, "Main", ListPages);
            PhoneTop(p, Pane(p, main, "Top", w, 636, 24, 0, "round_top"));
            RectTransform low = Pane(p, main, "Low", w, 664, 24, 636, "round_bottom");
            RectTransform tabs = p.Group(low, "Tabs", TabPages);
            p.Tabs(tabs, AsoUI.TABS_LIST, 28, 4, 76, 568, 26, 32, 18, TabPages, TabKeys);
            p.Edge(low, AsoUI.K_SETTINGS, "Settings", 644, 8, 72, 68, 34, 35.25f, "settings", nameof(AsoUI._UI_Settings));
            RectTransform head = p.Group(low, "Playlist", AsoUI.PG_PLAYLIST);
            p.PutPlain(AsoUI.T_LIST_NAME, p.Header(head, 68, 8, 72, w - 90, 32, 22));
            AsoUiPanel.RowLook look = new AsoUiPanel.RowLook { pad = 28, number = 44, size = 26, sub = 22, failed = 84, status = 110, gap = 10 };
            p.Pool(low, AsoUI.POOL_LIST, 84, w, 76, 5, 5, look, ListPages);
            Search(p, low, 84, w, 76, 64, Phone);
            Strips(p, low, 476, w, 80, Phone, 160);
            AddLinkKey(p, low, 564, w, 80, Phone);

            RectTransform rest = p.Group(canvas, "Pages", AsoUI.PG_GENERAL, AsoUI.PG_HOST, AsoUI.PG_LANGUAGE, AsoUI.PG_TRACKS, AsoUI.PG_ADD_SUBTITLE, AsoUI.PG_ADD_LINK);
            RectTransform pane = Pane(p, rest, "Pane", w, 1300, 24);
            int[] settings = { AsoUI.PG_GENERAL, AsoUI.PG_HOST };
            RectTransform pageTabs = p.Group(pane, "Tabs", settings);
            p.Tabs(pageTabs, AsoUI.TABS_SETTINGS, 28, 8, 76, 568, 26, 32, 18, settings, new[] { "ui.settings", "ui.host" });
            p.Edge(pageTabs, -1, "Close", 644, 12, 72, 68, 34, 38.08f, "remove", nameof(AsoUI._UI_Close));
            // A gap parts the groups, because headings leave no room for the last rows.
            const float gap = 22;
            RectTransform general = p.Group(pane, "General", AsoUI.PG_GENERAL);
            float y = General(p, general, 92, w, Phone);
            y = Picture(p, general, y + gap, w, Phone);
            Subtitles(p, general, y + gap, w, Phone);
            float list = Host(p, p.Group(pane, "Host", AsoUI.PG_HOST), Phone, w, 88, 72, 72, 28, 1200, 80, 212);

            p.Put(AsoUI.T_PAGE_TITLE, p.Header(p.Group(pane, "Page", AsoUI.PG_LANGUAGE, AsoUI.PG_TRACKS, AsoUI.PG_ADD_SUBTITLE, AsoUI.PG_ADD_LINK), 80, 8, 72, w, 32, 0));
            p.Pool(pane, AsoUI.POOL_PICK, 92, w, 76, 15, 15, look, PickPages);
            p.Pick(AsoUI.PICK_LANGUAGE, 92, 76, 15, 26, 22);
            p.Pick(AsoUI.PICK_TRACKS, 92, 76, 14, 26, 22);
            p.Pick(AsoUI.PICK_PLAYERS, list, 76, 10, 26, 22);
            TracksStrip(p, pane, 1196, w, 80, 200, Phone);
            AddLink(p, p.Group(pane, "Add Link", AsoUI.PG_ADD_LINK), w, Phone);
            AddSubtitle(p, p.Group(pane, "Add Subtitle", AsoUI.PG_ADD_SUBTITLE), w, Phone);
        }

        private static void PhoneTop(AsoUiPanel p, RectTransform pane)
        {
            const float third = 664f / 3;
            const float fifth = 132.4f;
            const float h = 80;
            p.PutPlain(AsoUI.T_TITLE, p.Text(pane, "Title", 28, 16, 664, 42, 32, 600, AsoUI.PAL_TEXT));
            p.Status(pane, 28, 56, 664, 32, 22, 16, 0, 26, 10);
            RectTransform clock = Clock(pane, 200);
            p.Seek(clock, 28, 106, 664, 68, 12, new Vector2(8, 36), 22);
            p.Put(AsoUI.T_ELAPSED, p.Text(clock, "Elapsed", 28, 164, 200, 34, 26, 600, AsoUI.PAL_TEXT));
            p.Put(AsoUI.T_DURATION, p.Text(clock, "Duration", 492, 164, 200, 34, 26, 500, AsoUI.PAL_SOFT, 2));
            p.Live(clock, 692, 164, 140, 34, 22);
            p.Bank(pane, 28, 210, 96, new float[] { 102, 102, 142, 102, 102 }, 40, 128);
            p.Stop(pane, 586, 210, 106, 96, 40, 2);

            p.Text(pane, "Only You", 28, 326, 664, 28, 22, 600, AsoUI.PAL_SOFT, 0, "", "ui.onlyyou");
            Offer(p, pane, AsoUI.LAYOUT_MOBILE, AsoUiPanel.At(452, 312, 240, 46, 0, 22, 16));
            p.Key(pane, AsoUI.K_MUTE, "Mute", AsoUiPanel.At(28, 362, 84, 72, 34), "volume", null, false, nameof(AsoUI._UI_Mute));
            p.Volume(pane, 136, 362, 488, 72, 8, 28);
            p.Put(AsoUI.T_VOLUME, p.Text(pane, "Volume Value", 632, 362, 60, 72, 26, 600, AsoUI.PAL_TEXT, 2));

            Button Cell(Transform tray, int k, string name, float x, float w, string icon, string key, int extras, string method)
            {
                return p.Key(tray, k, name, AsoUiPanel.In(x, 0, w, h, 30, 20, 15, extras), icon, key, false, method);
            }

            RectTransform own = p.Tray(pane, "Own", 28, 442, 664, h);
            Cell(own, AsoUI.K_SUBTITLES, "Subtitles", 0, third, "subtitles", "ui.subtitles", AsoUiPanel.Mark, nameof(AsoUI._UI_SubtitleKey));
            AsoUiPanel.Written(Cell(own, AsoUI.K_RESYNC, "Resync", third, third, "resync", "ui.resync", 0, nameof(AsoUI._UI_Resync)));
            Cell(own, AsoUI.K_RELOAD, "Reload", 2 * third, third, "reload", "ui.reload", 0, nameof(AsoUI._UI_Reload));

            RectTransform tray = p.Tray(pane, "Modes", 28, 542, 4 * fifth, h);
            AsoUiPanel.Look speed = AsoUiPanel.In(0, 0, fifth, h, 30, 20, 15, AsoUiPanel.MarkAndDot);
            speed.glyph = "1\u00D7";
            p.Key(tray, AsoUI.K_SPEED, "Speed", speed, null, "ui.speed", false, nameof(AsoUI._UI_Speed));
            RectTransform modes = AsoUiPanel.Box(tray, "Beside Speed", fifth, 0, 3 * fifth, h);
            AsoUiPanel.Written(Cell(modes, AsoUI.K_REPEAT, "Repeat", 0, fifth, "repeat_all", "ui.repeat", AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_Repeat)));
            Cell(modes, AsoUI.K_SHUFFLE, "Shuffle", fifth, fifth, "shuffle", "ui.shuffle", AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_Shuffle));
            Cell(modes, AsoUI.K_AB, "A-B Loop", 2 * fifth, fifth, "ab_loop", "ui.ab", AsoUiPanel.MarkAndDot, nameof(AsoUI._UI_AB));
            RectTransform open = AsoUiPanel.Box(tray, "Speed Open", fifth, 0, 3 * fifth, h);
            p.SpeedCells(open, 0, h, new[] { 124, 124, 149.2f }, 30, 26);
            p.SpeedSwap(open.gameObject, modes.gameObject);
            AsoUiPanel.Look key = AsoUiPanel.At(565.6f, 542, 126.4f, h, 30, 20, 15, AsoUI.STYLE_KEY, AsoUiPanel.Dot);
            AsoUiPanel.Written(p.Key(pane, AsoUI.K_LOCK, "Lock", key, "unlock", "ui.open.short", false, nameof(AsoUI._UI_Lock)));
        }

        // In the place of the first row of a long playlist.
        private static void Search(AsoUiPanel p, RectTransform pane, float y, float w, float pitch, float h, Kit kit)
        {
            RectTransform page = p.Group(pane, "Playlist Search", AsoUI.PG_PLAYLIST);
            float whole = w - 2 * kit.pad;
            p.Field(page, AsoUI.F_SEARCH, "Search", kit.pad, y + (pitch - h) / 2, whole, h, "search", kit.small ? kit.soft : kit.size, kit.small ? 13 : 20, "ui.search", nameof(AsoUI._UI_FocusSearch));
            GameObject none = p.Text(page, "Nothing Found", kit.pad, y + pitch, whole, pitch, kit.size, 500, AsoUI.PAL_SOFT, 1, "", "ui.search.none").gameObject;
            p.ui.searchNone[kit.layout] = none;
            none.SetActive(false);
        }

        // The actions of the selected row, or what follows the queue.
        private static RectTransform Strips(AsoUiPanel p, RectTransform pane, float y, float w, float h, Kit kit, float clear)
        {
            RectTransform strips = AsoUiPanel.Box(pane, "Strips", 0, y, w, h);
            float whole = w - 2 * kit.pad;
            float smallest = kit.small ? 12 : kit.vr ? 16 : 14;

            // One tray over the whole width. On desktop the words say enough, and arrows leave them room.
            void Cells(RectTransform parent, float[] widths, string[] names, int[] ks, string[] icons, string[] keys, string[] methods)
            {
                RectTransform tray = p.Tray(parent, "Actions", kit.pad, 0, whole, h);
                float x = 0;
                for (int i = 0; i < widths.Length; i++)
                {
                    bool turns = ks[i] == AsoUI.K_PAGE_UP || ks[i] == AsoUI.K_PAGE_DOWN;
                    bool arrow = kit.small && (ks[i] == AsoUI.K_ROW_UP || ks[i] == AsoUI.K_ROW_DOWN);
                    p.Key(tray, ks[i], names[i], AsoUiPanel.In(x, 0, widths[i], h, kit.icon, arrow ? 0 : kit.tile, smallest, turns ? 0 : AsoUiPanel.Dot), kit.small && !arrow ? null : icons[i], arrow ? null : keys[i], kit.small, methods[i]);
                    x += widths[i];
                }
            }

            RectTransform box = p.Group(strips, "Strip", AsoUI.PG_QUEUE, AsoUI.PG_PLAYLISTS);
            RectTransform actions = AsoUiPanel.Box(box, "Row Actions", 0, 0, w, h);
            RectTransform rest = AsoUiPanel.Box(box, "What Follows", 0, 0, w, h);
            p.ui.stripRow[kit.layout] = actions.gameObject;
            p.ui.stripRest[kit.layout] = rest.gameObject;
            float[] row = kit.small ? new float[] { 114, 114, 44, 44, 84 } : kit.vr ? new float[] { 176, 160, 128, 128, 152 } : new float[] { 156, 142, 116, 116, 134 };
            Cells(actions, row, new[] { "Play Now", "Play Next", "Up", "Down", "Remove" },
                new[] { AsoUI.K_ROW_PLAY, AsoUI.K_ROW_NEXT, AsoUI.K_ROW_UP, AsoUI.K_ROW_DOWN, AsoUI.K_ROW_REMOVE }, new[] { "play", "play_next", "up", "down", "remove" }, new[] { "ui.playnow", "ui.playnext", "ui.up", "ui.down", "ui.remove" },
                new[] { nameof(AsoUI._UI_RowPlay), nameof(AsoUI._UI_RowNext), nameof(AsoUI._UI_RowUp), nameof(AsoUI._UI_RowDown), nameof(AsoUI._UI_RowRemove) });
            actions.gameObject.SetActive(false);

            float clearX = w - kit.pad - clear;
            AsoUiPanel.Look look = AsoUiPanel.At(clearX, 0, clear, h, kit.icon, kit.tile, smallest, AsoUI.STYLE_KEY, AsoUiPanel.Dot);
            AsoUiPanel.Written(p.Key(rest, AsoUI.K_CLEAR, "Clear", look, "clear", "ui.clear", kit.small, nameof(AsoUI._UI_Clear)));
            float a = (float)Math.Round(kit.size * 1.28f);
            float b = (float)Math.Round(kit.soft * 1.3f);
            float top = (h - a - b) / 2;
            float room = clearX - kit.pad - 24;
            p.PutPlain(AsoUI.T_THEN_LIST, p.Text(rest, "Then", kit.pad, top, room, a, kit.size, 500, AsoUI.PAL_TEXT));
            p.Put(AsoUI.T_THEN_TRACK, p.Text(rest, "Track", kit.pad, top + a, room, b, kit.soft, 500, AsoUI.PAL_SOFT));

            Cells(p.Group(strips, "History Strip", AsoUI.PG_HISTORY), new[] { whole / 2, whole / 2 }, new[] { "Play Again", "Add to Queue" }, new[] { AsoUI.K_HISTORY_PLAY, AsoUI.K_HISTORY_ADD },
                new[] { "play", "plus" }, new[] { "ui.playagain", "ui.add" }, new[] { nameof(AsoUI._UI_HistoryPlay), nameof(AsoUI._UI_HistoryAdd) });
            float quarter = whole / 4;
            // A mouse has a wheel to turn pages.
            Cells(p.Group(strips, "Playlist Strip", AsoUI.PG_PLAYLIST), kit.small ? new[] { whole / 2, whole / 2 } : new[] { quarter, quarter, quarter, quarter }, new[] { "Play Track", "Add to Queue", "Page Up", "Page Down" },
                new[] { AsoUI.K_TRACK_PLAY, AsoUI.K_TRACK_ADD, AsoUI.K_PAGE_UP, AsoUI.K_PAGE_DOWN }, new[] { "play", "plus", "up", "down" }, new[] { "ui.playnow", "ui.add", "ui.pageup", "ui.pagedown" },
                new[] { nameof(AsoUI._UI_TrackPlay), nameof(AsoUI._UI_TrackAdd), nameof(AsoUI._UI_PageUp), nameof(AsoUI._UI_PageDown) });
            return strips;
        }

        private static void AddLinkKey(AsoUiPanel p, RectTransform pane, float y, float w, float h, Kit kit)
        {
            AsoUiPanel.Look look = AsoUiPanel.At(kit.pad, y, w - 2 * kit.pad, h, kit.icon, kit.soft, kit.vr ? 20 : 18);
            p.Key(p.Group(pane, "Add Link Key", ListPages), AsoUI.K_ADD_LINK, "Add a Link", look, "plus", "ui.addlink", true, nameof(AsoUI._UI_AddLink));
        }

        private static void TracksStrip(AsoUiPanel p, RectTransform pane, float y, float w, float h, float remove, Kit kit)
        {
            RectTransform strip = AsoUiPanel.Box(p.Group(pane, "Track Strip", AsoUI.PG_TRACKS), "Actions", 0, y, w, h);
            float smallest = kit.small ? 12 : kit.vr ? 16 : 15;
            float size = kit.vr ? kit.tile : kit.soft;
            float add = kit.pad + remove + 8;
            p.Key(strip, AsoUI.K_SUB_REMOVE, "Remove", AsoUiPanel.At(kit.pad, 0, remove, h, kit.icon, size, smallest, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "remove", "ui.remove", true, nameof(AsoUI._UI_SubRemove));
            p.Key(strip, AsoUI.K_SUB_PAGE, "Add a Subtitle Link", AsoUiPanel.At(add, 0, w - kit.pad - add, h, kit.icon, size, smallest), "plus", "ui.sub.title", true, nameof(AsoUI._UI_SubPage));
        }

        private static float Heading(AsoUiPanel p, RectTransform page, float y, float w, string key)
        {
            p.Text(page, "Heading", Desktop.pad, y + 4, w - 2 * Desktop.pad, 30, Desktop.soft, 600, AsoUI.PAL_SOFT, 0, "", key);
            return y + 36;
        }

        private static TextMeshProUGUI Caption(AsoUiPanel p, RectTransform page, float y, float w, float h, Kit kit, string key, float taken)
        {
            return p.Fit(p.Text(page, "Label", kit.pad, y, w - 2 * kit.pad - taken - 12, h, kit.size, 500, AsoUI.PAL_TEXT, 0, "", key), kit.small ? 13 : 18);
        }

        private static float SwitchRow(AsoUiPanel p, RectTransform page, float y, float w, float h, Kit kit, string key, int id, string method)
        {
            float high = kit.small ? 28 : 44;
            p.Switch(page, id, method.Substring(4), kit.pad, y, w - 2 * kit.pad, h, w - 2 * kit.pad - high * 1.75f, high, method);
            p.SwitchLabel(id, Caption(p, page, y, w, h, kit, key, high * 1.75f));
            return y + h;
        }

        private static float StepperRow(AsoUiPanel p, RectTransform page, float y, float w, Kit kit, string key, int id, bool arrows, string method)
        {
            Caption(p, page, y, w, kit.row, kit, key, kit.wide);
            p.Stepper(page, id, w - kit.pad - kit.wide, y + kit.row / 2, kit.wide, kit.high, kit.size, arrows, method);
            return y + kit.row;
        }

        private static float LinkRow(AsoUiPanel p, RectTransform page, float y, float w, Kit kit, string key, int value, string method)
        {
            p.Link(page, method.Substring(4), y, w, kit.row, kit.pad, method);
            Caption(p, page, y, w, kit.row, kit, key, kit.wide);
            p.Put(value, p.Fit(p.Text(page, "Value", w - kit.pad - kit.wide, y, kit.wide - (kit.small ? 24 : 32), kit.row, kit.size, 500, AsoUI.PAL_SOFT), 13, 2));
            return y + kit.row;
        }

        private static float General(AsoUiPanel p, RectTransform page, float y, float w, Kit kit)
        {
            y = SwitchRow(p, page, y, w, kit.row, kit, "ui.set.spatial", AsoUI.W_SPATIAL, nameof(AsoUI._UI_Spatial));
            y = SwitchRow(p, page, y, w, kit.row, kit, "ui.set.follow", AsoUI.W_FOLLOW, nameof(AsoUI._UI_Follow));
            y = StepperRow(p, page, y, w, kit, "ui.set.offset", AsoUI.S_OFFSET, false, "_UI_Offset");
            if (kit.vr) y = StepperRow(p, page, y, w, kit, "ui.set.remote", AsoUI.S_REMOTE, true, "_UI_Remote");
            Caption(p, page, y, w, kit.row, kit, "ui.set.colours", kit.wide);
            p.Colours(page, w - kit.pad - kit.wide, y + kit.row / 2, kit.wide, kit.high, kit.soft, kit.small ? 12 : 17);
            return LinkRow(p, page, y + kit.row, w, kit, "ui.set.language", AsoUI.T_LANGUAGE, nameof(AsoUI._UI_Language));
        }

        private static float Picture(AsoUiPanel p, RectTransform page, float y, float w, Kit kit)
        {
            y = StepperRow(p, page, y, w, kit, "ui.set.brightness", AsoUI.S_BRIGHTNESS, false, "_UI_Brightness");
            y = StepperRow(p, page, y, w, kit, "ui.set.resolution", AsoUI.S_RESOLUTION, true, "_UI_Resolution");
            y = SwitchRow(p, page, y, w, kit.row, kit, "ui.set.latency", AsoUI.W_LATENCY, nameof(AsoUI._UI_Latency));
            y = StepperRow(p, page, y, w, kit, "ui.set.backend", AsoUI.S_BACKEND, true, "_UI_Backend");
            return StepperRow(p, page, y, w, kit, "ui.set.url", AsoUI.S_URL, true, "_UI_Url");
        }

        private static float Subtitles(AsoUiPanel p, RectTransform page, float y, float w, Kit kit)
        {
            y = SwitchRow(p, page, y, w, kit.row, kit, "ui.set.subtitles", AsoUI.W_SUBTITLES, nameof(AsoUI._UI_Subtitles));
            y = LinkRow(p, page, y, w, kit, "ui.set.track", AsoUI.T_TRACK, nameof(AsoUI._UI_Tracks));
            y = StepperRow(p, page, y, w, kit, "ui.set.size", AsoUI.S_SUB_SIZE, false, "_UI_SubSize");
            y = StepperRow(p, page, y, w, kit, "ui.set.suboffset", AsoUI.S_SUB_OFFSET, false, "_UI_SubOffset");
            if (kit.vr) y = SwitchRow(p, page, y, w, kit.row, kit, "ui.set.attach", AsoUI.W_ATTACH, nameof(AsoUI._UI_Attach));
            y = SwitchRow(p, page, y, w, kit.row, kit, "ui.set.hideviewer", AsoUI.W_HIDE_VIEWER, nameof(AsoUI._UI_HideViewer));
            float whole = w - 2 * kit.pad;
            AsoUiPanel.Look add = AsoUiPanel.At(kit.pad, y, whole, kit.row, kit.small ? 20 : 30, kit.soft, kit.small ? 13 : 17);
            add.box = new Rect(0, (kit.row - kit.high - 4) / 2, whole, kit.high + 4);
            p.Key(page, AsoUI.K_SUB_ROW, "Add a Subtitle Link", add, "plus", "ui.sub.title", true, nameof(AsoUI._UI_SubRow));
            return y + kit.row;
        }

        // Only on desktop: the other devices have no key to copy a text.
        private static void CurrentLink(AsoUiPanel p, RectTransform page, float y, float w)
        {
            RectTransform row = AsoUiPanel.Box(page, "Current Link", 0, y, w, Desktop.row);
            Caption(p, row, 0, w, Desktop.row, Desktop, "ui.set.link", Desktop.wide);
            p.Field(row, AsoUI.F_CURRENT, "Link", w - Desktop.pad - Desktop.wide, (Desktop.row - Desktop.high) / 2, Desktop.wide, Desktop.high, "link", 16, 13, "ui.nothing", nameof(AsoUI._UI_FocusCurrent));
            p.ui.currentLinkRow = row.gameObject;
        }

        // Returns where the list of players starts.
        private static float Host(AsoUiPanel p, RectTransform page, Kit kit, float w, float y, float h, float buttons, float answered, float stripY, float stripH, float diagnostics)
        {
            float pad = kit.pad;
            float whole = w - 2 * pad;
            float smallest = kit.small ? 13 : 17;

            void Line(string label, int step, string method)
            {
                Caption(p, page, y, w, h, kit, label, kit.wide);
                p.Stepper(page, step, w - pad - kit.wide, y + h / 2, kit.wide, kit.small ? 36 : 60, kit.size, true, method, kit.vr ? 76 : 0);
                y += h;
            }

            Line("ui.host.stereo", AsoUI.S_STEREO, "_UI_Stereo");
            if (kit.small)
            {
                y = SwitchRow(p, page, y, w, h, kit, "ui.host.swap", AsoUI.W_SWAP, nameof(AsoUI._UI_Swap));
                p.SwitchDot(AsoUI.W_SWAP);
                y = SwitchRow(p, page, y, w, h, kit, "ui.host.full", AsoUI.W_FULL, nameof(AsoUI._UI_Full));
                p.SwitchDot(AsoUI.W_FULL);
            }
            else
            {
                const float high = 68;
                RectTransform tray = p.Tray(page, "Eyes", pad, y + 4, whole, high);
                p.Key(tray, AsoUI.K_SWAP, "Swap Eyes", AsoUiPanel.In(0, 0, whole / 2, high, 0, kit.soft, smallest, AsoUiPanel.MarkAndDot), null, "ui.host.swap", true, nameof(AsoUI._UI_Swap));
                p.Key(tray, AsoUI.K_FULL, "Full Frames", AsoUiPanel.In(whole / 2, 0, whole / 2, high, 0, kit.soft, smallest, AsoUiPanel.MarkAndDot), null, "ui.host.full", true, nameof(AsoUI._UI_Full));
                y += high + 8;
            }
            Line("ui.host.projection", AsoUI.S_PROJECTION, "_UI_Projection");
            y += kit.small ? 6 : kit.vr ? 16 : 8;

            float cell = (whole - 8) / 2;
            float icon = kit.small ? 22 : 32;
            p.Key(page, AsoUI.K_RELOAD_ALL, "Reload For All", AsoUiPanel.At(pad, y, cell, buttons, icon, kit.soft, smallest, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "reload_all", "ui.host.reload", true, nameof(AsoUI._UI_ReloadAll));
            p.Key(page, AsoUI.K_ROLL_CALL, "Roll Call", AsoUiPanel.At(pad + cell + 8, y, cell, buttons, icon, kit.soft, smallest, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "roll_call", "ui.host.roll", true, nameof(AsoUI._UI_RollCall));
            y += buttons + (kit.small ? 10 : kit.vr ? 18 : 14);
            p.Put(AsoUI.T_ANSWERED, p.Fit(p.Text(page, "Answered", pad, y, whole, answered, kit.soft, 600, AsoUI.PAL_SOFT), kit.small ? 13 : 16));

            float grant = whole - 8 - diagnostics;
            float strip = kit.small ? 12 : 16;
            icon = kit.small ? 20 : 32;
            AsoUiPanel.Written(p.Key(page, AsoUI.K_GRANT, "Grant", AsoUiPanel.At(pad, stripY, grant, stripH, icon, kit.soft, strip, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "grant", "ui.host.pick", true, nameof(AsoUI._UI_Grant)));
            p.Key(page, AsoUI.K_DIAGNOSTICS, "Diagnostics", AsoUiPanel.At(pad + grant + 8, stripY, diagnostics, stripH, icon, kit.soft, strip, AsoUI.STYLE_KEY, AsoUiPanel.Mark), "diagnostics", "ui.host.diagnostics", true, nameof(AsoUI._UI_Diagnostics));
            return y + answered + 4;
        }

        private static void AddLink(AsoUiPanel p, RectTransform page, float w, Kit kit)
        {
            const float y = 118;
            const float high = 84;
            float pad = kit.pad;
            float whole = w - 2 * pad;
            p.Text(page, "Link Label", pad, y, whole, 40, kit.soft, 500, AsoUI.PAL_SOFT, 0, "", "ui.link.main");
            p.Field(page, AsoUI.F_MAIN, "Link", pad, y + 44, whole, high, "link", kit.size, 20, null, nameof(AsoUI._UI_FocusMain));
            RectTransform error = AsoUiPanel.Box(page, "Link Error", pad, y + 130, whole, 44);
            p.Put(AsoUI.T_LINK_ERROR, p.Notice(error, "Error", 0, 0, whole, 44, "warning", 32, 16, kit.soft, 600, 18, AsoUI.PAL_WARN, 0, out _));
            p.ui.linkErrorBox[kit.layout] = error.gameObject;
            error.gameObject.SetActive(false);
            p.Text(page, "Alternate Label", pad, y + 196, whole, 40, kit.soft, 500, AsoUI.PAL_SOFT, 0, "", "ui.link.alt");
            p.Field(page, AsoUI.F_ALTERNATE, "Alternate Link", pad, y + 240, whole, high, "link_alternate", kit.size, 20, null, nameof(AsoUI._UI_FocusAlternate));
            p.Switch(page, AsoUI.W_LIVE, "Live", pad, y + 348, 496, 84, 0, 44, nameof(AsoUI._UI_LinkLive));
            p.SwitchLabel(AsoUI.W_LIVE, p.Text(page, "Live Label", pad + 96, y + 348, 400, 84, kit.size, 500, AsoUI.PAL_TEXT, 0, "", "ui.live"));
            float cell = (whole - 8) / 2;
            p.Key(page, AsoUI.K_LINK_PLAY, "Play Now", AsoUiPanel.At(pad, y + 456, cell, 88, 32, kit.soft, 18, AsoUI.STYLE_KEY, AsoUiPanel.Dot), "play", "ui.playnow", true, nameof(AsoUI._UI_LinkPlay));
            AsoUiPanel.Written(p.Key(page, AsoUI.K_LINK_ADD, "Add", AsoUiPanel.At(pad + cell + 8, y + 456, cell, 88, 32, kit.soft, 18, AsoUI.STYLE_STRONG, AsoUiPanel.Dot), "plus", "ui.add", true, nameof(AsoUI._UI_LinkAdd)));
        }

        private static void AddSubtitle(AsoUiPanel p, RectTransform page, float w, Kit kit)
        {
            float pad = kit.pad;
            bool small = kit.small;
            float whole = w - 2 * pad;
            float y = small ? 72 : 104;
            float label = small ? 28 : 40;
            float field = small ? 48 : 84;
            float row = small ? 49 : 96;
            float smallest = small ? 13 : 18;
            p.Text(page, "Link Label", pad, y, whole, label, kit.soft, 500, AsoUI.PAL_SOFT, 0, "", "ui.sub.link");
            y += label + 4;
            p.Field(page, AsoUI.F_SUBTITLE, "Subtitle Link", pad, y, whole, field, "link", kit.size, smallest, null, nameof(AsoUI._UI_FocusSubtitle));
            y += field + (small ? 8 : 12);
            float wide = small ? 212 : 360;
            p.Put(AsoUI.T_SUB_LANGUAGE, Caption(p, page, y, w, row, kit, "ui.set.language", wide));
            p.Stepper(page, AsoUI.S_SUB_LANGUAGE, w - pad - wide, y + row / 2, wide, kit.high, kit.size, true, "_UI_SubLanguage");
            y += row + (small ? 8 : 12);
            float notice = small ? 24 : 40;
            p.Put(AsoUI.T_SUB_NOTICE, p.Notice(page, "Notice", pad, y, whole, notice, "warning", small ? 20 : 32, small ? 8 : 12, kit.soft, 500, smallest, AsoUI.PAL_SOFT, 0, out Image icon));
            p.ui.noticeIcon[kit.layout] = icon;
            y += notice + (small ? 16 : 24);
            float cell = small ? 196 : (whole - 8) / 2;
            float button = small ? 48 : 88;
            AsoUiPanel.Written(p.Key(page, AsoUI.K_SUB_ADD, "Add Subtitles", AsoUiPanel.At(pad, y, cell, button, small ? 20 : 32, kit.soft, smallest, AsoUI.STYLE_STRONG, AsoUiPanel.Dot), "plus", "ui.sub.submit", true, nameof(AsoUI._UI_SubAdd)));
            p.Put(AsoUI.T_SUB_USED, p.Fit(p.Text(page, "Used", pad + cell + 16, y, whole - cell - 16, button, kit.soft, 500, AsoUI.PAL_SOFT), smallest));
        }

        // The origin is the middle of the face.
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
            // Held by the title. Not part of the canvas with the keys: the laser has to reach the pickup behind it.
            RectTransform title = Sheet(shown, "Grip", 240, 84, RemoteScale, new Vector3(-120, 200, 0) * RemoteScale);
            p.Shape(title, "Pane", 0, 0, 240, 84, AsoUI.PAL_PANEL, 24, "round_top");
            p.PutPlain(AsoUI.T_TITLE, p.TwoLines(title, "Title", 16, 12, 208, 19, 24, 600, AsoUI.PAL_TEXT));
            p.Put(AsoUI.T_TIMES, p.Text(title, "Time", 16, 60, 208, 22, 16, 500, AsoUI.PAL_SOFT));

            RectTransform canvas = Surface(shown, "Panel", 240, 316, RemoteScale, new Vector3(-120, 116, 0) * RemoteScale);
            RectTransform face = Pane(p, canvas, "Face", 240, 316, 24, 0, "round_bottom");
            const float h = 64;
            p.Bank(face, 16, 8, 76, new float[] { 63, 82, 63 }, 30, 64);
            RectTransform volume = p.Tray(face, "Volume", 16, 92, 208, h);
            const float third = 208f / 3;
            p.Key(volume, AsoUI.K_MUTE, "Mute", AsoUiPanel.In(0, 0, third, h, 28, 15), "volume", null, false, nameof(AsoUI._UI_Mute));
            p.Put(AsoUI.T_VOLUME, p.ui.keyLabel[AsoUI.K_MUTE]);
            p.Key(volume, AsoUI.K_VOLUME_DOWN, "Quieter", AsoUiPanel.In(third, 0, third, h, 28), "minus", null, false, nameof(AsoUI._UI_VolumeDown));
            p.Key(volume, AsoUI.K_VOLUME_UP, "Louder", AsoUiPanel.In(2 * third, 0, third, h, 28), "plus", null, false, nameof(AsoUI._UI_VolumeUp));
            AsoUiPanel.Written(p.Key(face, AsoUI.K_RESYNC, "Resync", AsoUiPanel.At(16, 164, 208, h, 26, 16, 12), "resync", "ui.resync", true, nameof(AsoUI._UI_Resync)));
            RectTransform own = p.Tray(face, "Own", 16, 236, 208, h);
            p.Key(own, AsoUI.K_SUBTITLES, "Subtitles", AsoUiPanel.In(0, 0, 104, h, 28, 15, 11, AsoUiPanel.Mark), "subtitles", "ui.subtitles", false, nameof(AsoUI._UI_SubtitleKey));
            p.Key(own, AsoUI.K_RELOAD, "Reload", AsoUiPanel.In(104, 0, 104, h, 28, 15, 11), "reload", "ui.reload", false, nameof(AsoUI._UI_Reload));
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
