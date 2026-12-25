// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.Udon;

namespace Asoyon.Editor
{
    // Builds the parts of a panel and fills the arrays of AsoUI. Positions are in canvas units from the top left.
    internal sealed class AsoUiPanel
    {
        public const int MarkAndDot = 3;
        public const int Mark = 1;
        public const int Dot = 2;

        public readonly AsoUI ui;
        public readonly UdonBehaviour target;

        private readonly int layouts;
        private readonly Color[] palette = AsoPalette.Default();
        private readonly Dictionary<string, Sprite> sprites;
        private readonly Dictionary<string, string> english = new Dictionary<string, string>();
        private readonly Material material;
        private readonly Font inputFont;
        private readonly TMP_FontAsset medium;
        private readonly TMP_FontAsset semibold;

        private readonly Dictionary<Graphic, int> paint = new Dictionary<Graphic, int>();
        private readonly List<TextMeshProUGUI> fitLabel = new List<TextMeshProUGUI>();
        private readonly List<Image> fitIcon = new List<Image>();
        private readonly List<float> fitShape = new List<float>();
        private readonly List<int> fitAlign = new List<int>();
        private readonly List<int> fitStart = new List<int> { 0 };
        private readonly List<GameObject> groups = new List<GameObject>();
        private readonly List<int> masks = new List<int>();
        private readonly List<int> groupStart = new List<int> { 0 };
        private readonly List<AsoUIRow> rows = new List<AsoUIRow>();
        private readonly List<int> poolStart = new List<int> { 0 };

        private int slot;
        private bool phone;
        // The bar and the remote have smaller corners and margins than the panels for VR and the phone.
        private bool small;
        private float radius;
        private float inset;

        public AsoUiPanel(GameObject host, int layouts)
        {
            this.layouts = layouts;
            ui = host.AddUdonSharpComponent<AsoUI>();
            target = UdonSharpEditorUtility.GetBackingUdonBehaviour(ui);
            sprites = AssetDatabase.LoadAllAssetsAtPath(AsoUiAssets.SheetPath).OfType<Sprite>().ToDictionary(s => s.name);
            material = AsoUiAssets.Load<Material>(AsoUiAssets.MaterialPath);
            inputFont = AsoUiAssets.Load<Font>(AsoUiAssets.InputFontPath);
            medium = AsoUiAssets.LoadFont("Sans", "Medium");
            semibold = AsoUiAssets.LoadFont("Sans", "SemiBold");
            foreach (KeyValuePair<string, string> entry in AsoLocFiles.ReadLanguage(AsoLocFiles.LocalizationPath + "/" + AsoLocFiles.Reference)) english[entry.Key] = entry.Value;

            ui.palette = palette;
            ui.palettes = AsoPalette.Choices(palette);
            ui.icons = new[]
            {
                "play", "pause", "repeat_all", "repeat_one", "volume", "volume_low", "mute", "lock", "unlock", "resync", "follow", "fullscreen",
                "fullscreen_exit", "grant", "revoke", "warning", "wait", "link", "check", "playing",
            }.Select(Sprite).ToArray();
            ui.locTargets = new TMP_Text[0];
            ui.locKeys = new int[0];
            ui.locArgs = new string[0];
            ui.keyButton = new Button[layouts * AsoUI.K_COUNT];
            ui.keyFill = new Image[layouts * AsoUI.K_COUNT];
            ui.keyIcon = new Image[layouts * AsoUI.K_COUNT];
            ui.keyGlyph = new TextMeshProUGUI[layouts * AsoUI.K_COUNT];
            ui.keyLabel = new TextMeshProUGUI[layouts * AsoUI.K_COUNT];
            ui.keyMark = new Image[layouts * AsoUI.K_COUNT];
            ui.keyDot = new Image[layouts * AsoUI.K_COUNT];
            ui.keyStyle = new int[layouts * AsoUI.K_COUNT];
            ui.texts = new TextMeshProUGUI[layouts * AsoUI.T_COUNT];
            ui.seekSlider = new Slider[layouts];
            ui.seekTrack = new Image[layouts];
            ui.seekFill = new GameObject[layouts];
            ui.seekHandle = new GameObject[layouts];
            ui.seekDot = new GameObject[layouts];
            ui.seekBracket = new RectTransform[layouts];
            ui.seekA = new RectTransform[layouts];
            ui.seekB = new RectTransform[layouts];
            ui.liveMark = new GameObject[layouts];
            ui.statusIcon = new Image[layouts];
            ui.statusLongIcon = new Image[layouts];
            ui.volumeSlider = new Slider[layouts];
            ui.speedBox = new GameObject[layouts];
            ui.speedHides = new GameObject[layouts];
            ui.poolScroll = new ScrollRect[layouts * 2];
            ui.poolThumb = new RectTransform[layouts * 2];
            ui.poolPitch = new float[layouts * 2];
            ui.poolVisible = new int[layouts * 2];
            ui.pickShape = new float[layouts * AsoUI.PICK_COUNT * 5];
            ui.tabRect = new RectTransform[layouts * 2 * AsoUI.TABS_EACH];
            ui.tabLabel = new TextMeshProUGUI[layouts * 2 * AsoUI.TABS_EACH];
            ui.tabPage = new int[layouts * 2 * AsoUI.TABS_EACH];
            ui.tabShape = new float[layouts * 2 * 5];
            ui.tabMark = new RectTransform[layouts * 2];
            ui.stripRow = new GameObject[layouts];
            ui.stripRest = new GameObject[layouts];
            ui.linkErrorBox = new GameObject[layouts];
            ui.listY = new float[layouts];
            ui.searchField = new InputField[layouts];
            ui.searchNone = new GameObject[layouts];
            ui.field = new VRCUrlInputField[layouts * AsoUI.F_COUNT];
            ui.fieldRing = new Image[layouts * AsoUI.F_COUNT];
            ui.fieldIcon = new Image[layouts * AsoUI.F_COUNT];
            ui.fieldHint = new GameObject[layouts * AsoUI.F_COUNT];
            ui.switchButton = new Button[layouts * AsoUI.W_COUNT];
            ui.switchTrack = new Image[layouts * AsoUI.W_COUNT];
            ui.switchHead = new Image[layouts * AsoUI.W_COUNT];
            ui.switchDot = new Image[layouts * AsoUI.W_COUNT];
            ui.switchLabel = new TextMeshProUGUI[layouts * AsoUI.W_COUNT];
            ui.noticeIcon = new Image[layouts];
            ui.offerKey = new RectTransform[layouts];
            ui.offerLabel = new TextMeshProUGUI[layouts];
        }

        public void Begin(int layout)
        {
            slot = layout;
            phone = layouts > 1 && layout == AsoUI.LAYOUT_MOBILE;
            small = layouts == 1 || layout == AsoUI.LAYOUT_DESKTOP;
            radius = small ? 12 : 16;
            inset = small ? 4 : 6;
        }

        public void End()
        {
            fitStart.Add(fitLabel.Count);
            groupStart.Add(groups.Count);
            while (poolStart.Count < (slot + 1) * 2 + 1) poolStart.Add(rows.Count);
        }

        public void Finish()
        {
            ui.paint = paint.Keys.ToArray();
            ui.paintToken = paint.Values.ToArray();
            ui.fitLabel = fitLabel.ToArray();
            ui.fitRect = fitLabel.Select(l => l.rectTransform).ToArray();
            ui.fitIcon = fitIcon.ToArray();
            ui.fitShape = fitShape.ToArray();
            ui.fitAlign = fitAlign.ToArray();
            ui.fitStart = fitStart.ToArray();
            ui.pageGroup = groups.ToArray();
            ui.pageMask = masks.ToArray();
            ui.groupStart = groupStart.ToArray();
            ui.poolRows = rows.ToArray();
            ui.poolStart = poolStart.ToArray();
            foreach (GameObject group in groups) group.SetActive(false);
            foreach (AsoUIRow row in rows) UdonSharpEditorUtility.CopyProxyToUdon(row);
            UdonSharpEditorUtility.CopyProxyToUdon(ui);
        }

        public string English(string key)
        {
            if (!english.TryGetValue(key, out string text)) throw new InvalidOperationException("No string " + key);
            return text;
        }

        private Sprite Sprite(string name)
        {
            if (!sprites.TryGetValue(name, out Sprite sprite)) throw new InvalidOperationException("No sprite " + name);
            return sprite;
        }

        private void Paint(Graphic graphic, int token)
        {
            graphic.color = palette[token];
            paint[graphic] = token;
        }

        // The same colour in every theme.
        public void PaintFixed(Graphic graphic, Color color)
        {
            graphic.color = color;
            paint.Remove(graphic);
        }

        private static float Round(float value)
        {
            return (float)Math.Round(value);
        }

        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            GameObject box = new GameObject(name, typeof(RectTransform));
            RectTransform rect = box.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private static void Middle(RectTransform rect, float pivotX)
        {
            float x = rect.anchoredPosition.x + pivotX * rect.sizeDelta.x;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(pivotX, 0.5f);
            rect.anchoredPosition = new Vector2(x, 0f);
        }

        private static void Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static void OwnCanvas(RectTransform rect, bool pressable)
        {
            Canvas canvas = rect.gameObject.AddComponent<Canvas>();
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1;
            canvas.vertexColorAlwaysGammaSpace = true;
            if (pressable) rect.gameObject.AddComponent<GraphicRaycaster>();
        }

        public Image Shape(Transform parent, string name, float x, float y, float w, float h, int token, float radius, string sprite = "round", bool pressable = false)
        {
            RectTransform rect = Box(parent, name, x, y, w, h);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = Sprite(sprite);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 32f / Mathf.Max(radius, 0.5f);
            Paint(image, token);
            image.material = material;
            image.raycastTarget = pressable;
            return image;
        }

        // The hit area of a control that draws less than it takes.
        private void Touch(RectTransform rect)
        {
            Image touch = rect.gameObject.AddComponent<Image>();
            touch.sprite = Sprite("empty");
            touch.material = material;
            touch.color = new Color(1f, 1f, 1f, 0f);
        }

        // Keys that belong together lie in one shape.
        public RectTransform Tray(Transform parent, string name, float x, float y, float w, float h)
        {
            return Shape(parent, name, x, y, w, h, AsoUI.PAL_KEY, radius).rectTransform;
        }

        public Image Icon(Transform parent, string name, float cx, float cy, float size, string sprite, int token)
        {
            RectTransform rect = Box(parent, name, cx - size / 2, cy - size / 2, size, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = Sprite(sprite);
            Paint(image, token);
            image.material = material;
            image.raycastTarget = false;
            return image;
        }

        public TextMeshProUGUI Text(Transform parent, string name, float x, float y, float w, float h, float size, int weight, int token, int align = 0, string sample = "", string key = null)
        {
            // An ellipsis also hides a line that is taller than its box, and letters of a fallback font need more height.
            float more = Mathf.Max(0f, 1.8f * size - h) / 2;
            RectTransform rect = Box(parent, name, x, y - more, w, h + 2 * more);
            rect.gameObject.AddComponent<CanvasRenderer>();
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = weight >= 600 ? semibold : medium;
            text.fontSize = size;
            Paint(text, token);
            text.alignment = align == 1 ? TextAlignmentOptions.Capline : align == 2 ? TextAlignmentOptions.CaplineRight : TextAlignmentOptions.CaplineLeft;
            text.enableWordWrapping = false;
            text.enableKerning = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            text.text = sample;
            if (key == null) return text;
            text.text = English(key);
            rect.gameObject.AddComponent<AsoLocalizedText>().key = key;
            return text;
        }

        // The baseline is where a browser puts it for the given line height.
        public TextMeshProUGUI TwoLines(Transform parent, string name, float x, float y, float w, float size, float line, int weight, int token)
        {
            TextMeshProUGUI text = Text(parent, name, x, y - (1.3f * size - line) / 2, w, 1.3f * size + line + 2, size, weight, token);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.enableWordWrapping = true;
            text.lineSpacing = (line / size - 1.3f) * 100f;
            return text;
        }

        // A name, a title or a link may look like a tag.
        private static TextMeshProUGUI Plain(TextMeshProUGUI text)
        {
            text.richText = false;
            return text;
        }

        public TextMeshProUGUI Fit(TextMeshProUGUI text, float smallest, int align = 0, Image icon = null, float iconSize = 0, float gap = 0)
        {
            RectTransform rect = text.rectTransform;
            fitLabel.Add(text);
            fitIcon.Add(icon);
            fitShape.AddRange(new[] { rect.anchoredPosition.x, rect.sizeDelta.x, iconSize, gap, text.fontSize, smallest });
            fitAlign.Add(align);
            text.alignment = TextAlignmentOptions.CaplineLeft;
            return text;
        }

        private TextMeshProUGUI IconAndText(Transform parent, string name, float x, float y, float w, float h, string icon, float iconSize, float gap, int iconToken,
            float size, int weight, int token, float smallest, int align, string key, out Image image)
        {
            image = Icon(parent, name + " Icon", x + iconSize / 2, y + h / 2, iconSize, icon, iconToken);
            return Fit(Text(parent, name, x, y, w, h, size, weight, token, 0, "", key), smallest, align, image, iconSize, gap);
        }

        public TextMeshProUGUI Put(int id, TextMeshProUGUI text)
        {
            ui.texts[slot * AsoUI.T_COUNT + id] = text;
            return text;
        }

        public TextMeshProUGUI PutPlain(int id, TextMeshProUGUI text)
        {
            return Put(id, Plain(text));
        }

        private static void Listen(EventTrigger trigger, EventTriggerType type, UdonBehaviour target, string method)
        {
            EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
            UnityEventTools.AddStringPersistentListener(entry.callback, target.SendCustomEvent, method);
            trigger.triggers.Add(entry);
        }

        // The ring only lies around the shape, so a key that is off never looks more lit than one that is on.
        private Button Press(GameObject host, Image state, bool main, string method, string hover = "field_ring", string pressed = "ring_pressed")
        {
            Button button = host.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Paint(state, main ? AsoUI.PAL_INK : AsoUI.PAL_LIT);
            Swap(button, state, Sprite(hover), Sprite(pressed));
            if (method != null) UnityEventTools.AddStringPersistentListener(button.onClick, target.SendCustomEvent, method);
            return button;
        }

        public static void Swap(Selectable control, Image state, Sprite hover, Sprite pressed)
        {
            control.targetGraphic = state;
            control.transition = Selectable.Transition.SpriteSwap;
            control.spriteState = new SpriteState { highlightedSprite = hover, pressedSprite = pressed };
        }

        private Image State(Transform parent, float outset, float corner)
        {
            RectTransform rect = Box(parent, "State", 0, 0, 1, 1);
            Fill(rect);
            rect.offsetMin = new Vector2(-outset, -outset);
            rect.offsetMax = new Vector2(outset, outset);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = Sprite("empty");
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 32f / corner;
            image.material = material;
            image.raycastTarget = false;
            return image;
        }

        // x, y, w and h are the hit area. The key is drawn in box, which is measured from its corner.
        public struct Look
        {
            public float x, y, w, h, icon, size, smallest;
            public Rect box;
            public int style, extras;
            public string glyph;
            public float glyphSize;
            // The width of the accent where it is narrower than the key.
            public float accent;
            // The middle of the icon of a bare key on the margin.
            public float centre;
        }

        public static Look At(float x, float y, float w, float h, float icon, float size = 0, float smallest = 0, int style = AsoUI.STYLE_KEY, int extras = 0)
        {
            return new Look { x = x, y = y, w = w, h = h, icon = icon, size = size, smallest = smallest, style = style, extras = extras, box = new Rect(0, 0, w, h) };
        }

        // A key in a tray.
        public static Look In(float x, float y, float w, float h, float icon, float size = 0, float smallest = 0, int extras = 0)
        {
            return At(x, y, w, h, icon, size, smallest, AsoUI.STYLE_BARE, extras);
        }

        // k is an AsoUI.K_*, or -1 for a button that never changes. wide puts the label beside the icon instead of below it.
        public Button Key(Transform parent, int k, string name, Look look, string icon, string key, bool wide, string method)
        {
            RectTransform hit = Box(parent, name, look.x, look.y, look.w, look.h);
            Touch(hit);
            Rect box = look.box;
            bool main = look.style == AsoUI.STYLE_PRIMARY || look.style == AsoUI.STYLE_STRONG;
            bool tray = look.centre == 0f && look.style != AsoUI.STYLE_KEY && look.style != AsoUI.STYLE_STRONG;
            bool low = box.height < 60;
            float cell = tray ? inset : 0f;
            float corner = radius - cell;
            float width = look.accent > 0f ? look.accent : box.width - 2 * cell;
            float height = box.height - 2 * cell;
            Image fill = Shape(hit, "Fill", box.x + (box.width - width) / 2, box.y + cell, width, height, main ? AsoUI.PAL_ACCENT : AsoUI.PAL_KEY, corner);
            if (look.style == AsoUI.STYLE_BARE) fill.color = new Color(fill.color.r, fill.color.g, fill.color.b, 0f);

            float outset = tray && !main ? low ? 3 : small ? 2 : 4 : 0;
            Image state = State(fill.transform, outset, corner + outset);
            if (look.centre > 0f)
            {
                float ring = Round(look.icon * 1.8f);
                RectTransform rect = state.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(look.centre, -box.height / 2);
                rect.sizeDelta = new Vector2(ring, ring);
            }
            Button button = main ? Press(hit.gameObject, state, true, method, tray ? "ring_inner_tray" : "ring_inner", "press") : Press(hit.gameObject, state, false, method);

            bool labelled = key != null || look.size > 0;
            int labelInk = main ? AsoUI.PAL_INK : AsoUI.PAL_TEXT;
            int ink = !main && labelled ? AsoUI.PAL_SOFT : labelInk;
            float middle = look.centre > 0f ? look.centre : box.center.x;
            Image image = null;
            TextMeshProUGUI glyph = null;
            TextMeshProUGUI label = null;
            if (labelled && wide)
            {
                float pad = !low ? 12 : tray && icon == null ? 4 : 8;
                if (icon != null) label = IconAndText(hit, "Label", box.x + pad, box.y, box.width - 2 * pad, box.height, icon, look.icon, low ? 8 : 12, ink, look.size, 500, labelInk, look.smallest, 1, key, out image);
                else label = Fit(Text(hit, "Label", box.x + pad, box.y, box.width - 2 * pad, box.height, look.size, 500, labelInk, 0, "", key), look.smallest, 1);
            }
            else if (labelled)
            {
                // Two units up, because letters hang below their line and the bar needs the room under them.
                float line = Round(look.size * 1.28f);
                float iconSize = look.icon - 4;
                float top = box.y + Round((box.height - iconSize - line) / 2) - 2;
                float pad = cell + (box.width < 120 ? 6 : box.width < 140 ? 10 : 12);
                if (icon != null) image = Icon(hit, "Icon", middle, top + iconSize / 2, iconSize, icon, ink);
                else glyph = Text(hit, "Glyph", box.x + 4, top, box.width - 8, iconSize, iconSize - 1, 600, labelInk, 1, look.glyph);
                label = Text(hit, "Label", box.x + pad, top + iconSize, box.width - 2 * pad, line, look.size, 500, labelInk, 1, "", key);
                if (key != null) Fit(label, look.smallest, 1);
            }
            else if (icon != null)
            {
                image = Icon(hit, "Icon", middle, box.center.y, look.icon, icon, ink);
            }
            else
            {
                glyph = Text(hit, "Glyph", box.x + 4, box.y, box.width - 8, box.height, look.glyphSize, 600, ink, 1, look.glyph);
            }

            if (k < 0) return button;
            int i = slot * AsoUI.K_COUNT + k;
            if (ui.keyButton[i] != null) throw new InvalidOperationException("Key " + k + " exists twice in layout " + slot);
            ui.keyButton[i] = button;
            ui.keyFill[i] = fill;
            ui.keyIcon[i] = image;
            ui.keyGlyph[i] = glyph;
            ui.keyLabel[i] = label;
            ui.keyStyle[i] = look.style;
            if ((look.extras & Mark) != 0)
            {
                Vector2 bar = low ? new Vector2(20, 3) : new Vector2(40, 4);
                ui.keyMark[i] = Shape(fill.transform, "Mark", (width - bar.x) / 2, height - bar.y - 3, bar.x, bar.y, AsoUI.PAL_TEXT, bar.y / 2);
                ui.keyMark[i].enabled = false;
            }
            if ((look.extras & Dot) != 0)
            {
                float size = low ? 8 : 10;
                float gap = low ? 4 : 8;
                ui.keyDot[i] = Shape(fill.transform, "Pending", width - size - gap, gap, size, size, AsoUI.PAL_TEXT, size / 2);
                ui.keyDot[i].enabled = false;
            }
            return button;
        }

        // For a key that AsoUI makes wider.
        public void Stretch(int k)
        {
            int i = slot * AsoUI.K_COUNT + k;
            Pin(ui.keyFill[i].rectTransform, Vector2.zero, Vector2.one);
            Pin(ui.keyGlyph[i].rectTransform, Vector2.zero, Vector2.one);
            Pin(ui.keyMark[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            Pin(ui.keyDot[i].rectTransform, Vector2.one, Vector2.one);
        }

        // Other anchors for the same place.
        private static void Pin(RectTransform rect, Vector2 min, Vector2 max)
        {
            Vector2 room = ((RectTransform)rect.parent).rect.size;
            Vector2 low = new Vector2(rect.anchoredPosition.x, room.y + rect.anchoredPosition.y - rect.sizeDelta.y);
            Vector2 high = low + rect.sizeDelta;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = low - Vector2.Scale(min, room);
            rect.offsetMax = high - Vector2.Scale(max, room);
        }

        // A bare key at the edge of a pane: the ink of its icon ends on the margin.
        public Button Edge(Transform parent, int k, string name, float x, float y, float w, float h, float icon, float centre, string sprite, string method)
        {
            Look look = At(x, y, w, h, icon, 0, 0, AsoUI.STYLE_BARE);
            look.centre = centre;
            return Key(parent, k, name, look, sprite, null, false, method);
        }

        public void Hold(Button button, string down, string up)
        {
            EventTrigger trigger = button.gameObject.AddComponent<EventTrigger>();
            Listen(trigger, EventTriggerType.PointerDown, target, down);
            Listen(trigger, EventTriggerType.PointerUp, target, up);
            Listen(trigger, EventTriggerType.PointerExit, target, up);
        }

        public void Tip(Button button, string enter)
        {
            EventTrigger trigger = button.gameObject.AddComponent<EventTrigger>();
            Listen(trigger, EventTriggerType.PointerEnter, target, enter);
            Listen(trigger, EventTriggerType.PointerExit, target, nameof(AsoUI._UI_TipOff));
        }

        // Play is as wide as its cell, but its accent is not. The remote has no Stop. With five widths, 10 seconds back and ahead stand beside Play.
        public void Bank(Transform parent, float x, float y, float h, float[] widths, float icon, float accent)
        {
            RectTransform tray = Tray(parent, "Transport", x, y, widths.Sum(), h);
            string[] names = { "Previous", "Back 10", "Play", "Ahead 10", "Next" };
            string[] icons = { "previous", "back_10", "play", "ahead_10", "next" };
            string[] methods = { nameof(AsoUI._UI_Previous), nameof(AsoUI._UI_SkipBack), nameof(AsoUI._UI_Play), nameof(AsoUI._UI_SkipAhead), nameof(AsoUI._UI_Next) };
            int[] keys = { AsoUI.K_PREVIOUS, AsoUI.K_SKIP_BACK, AsoUI.K_PLAY, AsoUI.K_SKIP_AHEAD, AsoUI.K_NEXT };
            float left = 0;
            int step = widths.Length == keys.Length ? 1 : 2;
            for (int i = 0; i < keys.Length; i += step)
            {
                float width = widths[i / step];
                bool skip = keys[i] == AsoUI.K_SKIP_BACK || keys[i] == AsoUI.K_SKIP_AHEAD;
                // The seek bar shows that a skip is on its way.
                Look look = In(left, 0, width, h, icon, 0, 0, skip ? 0 : Dot);
                if (keys[i] == AsoUI.K_PLAY)
                {
                    look.style = AsoUI.STYLE_PRIMARY;
                    look.accent = accent;
                    look.icon += Mathf.Floor(icon / 5);
                }
                Key(tray, keys[i], names[i], look, icons[i], null, false, methods[i]);
                left += width;
            }
        }

        // reach is what the hit area takes of the gap before the key.
        public void Stop(Transform parent, float x, float y, float w, float h, float icon, float reach)
        {
            Look look = At(x - reach, y, w + reach, h, icon, 0, 0, AsoUI.STYLE_KEY, Dot);
            look.box = new Rect(reach, 0, w, h);
            Key(parent, AsoUI.K_STOP, "Stop", look, "stop", null, false, nameof(AsoUI._UI_Stop));
        }

        // Slower, faster and back to normal. The value stands on the Speed key only.
        public void SpeedCells(RectTransform tray, float x, float h, float[] widths, float icon, float size)
        {
            RectTransform box = Box(tray, "Speed Keys", x, 0, widths.Sum(), h);
            Hold(Key(box, AsoUI.K_SPEED_MINUS, "Slower", In(0, 0, widths[0], h, icon), "minus", null, false, null), nameof(AsoUI._UI_SpeedMinus), nameof(AsoUI._UI_SpeedRelease));
            Hold(Key(box, AsoUI.K_SPEED_PLUS, "Faster", In(widths[0], 0, widths[1], h, icon), "plus", null, false, null), nameof(AsoUI._UI_SpeedPlus), nameof(AsoUI._UI_SpeedRelease));
            Key(box, AsoUI.K_SPEED_RESET, "Normal Speed", In(widths[0] + widths[1], 0, widths[2], h, icon - 2, size, size), "undo", null, true, nameof(AsoUI._UI_SpeedReset));
            ui.keyLabel[slot * AsoUI.K_COUNT + AsoUI.K_SPEED_RESET].text = "1\u00D7";
        }

        public void SpeedSwap(GameObject open, GameObject closed)
        {
            ui.speedBox[slot] = open;
            ui.speedHides[slot] = closed;
            open.SetActive(false);
        }

        private Slider Slider(RectTransform rect, string name, float w, float h, float thick, int fillToken, Vector2 knob, out Image track, out Image fill, out Image head)
        {
            float middle = h / 2;
            track = Shape(rect, "Track", 0, middle - thick / 2, w, thick, AsoUI.PAL_TRACK, thick / 2);
            RectTransform area = Box(rect, "Fill Area", 0, middle - thick / 2, w, thick);
            fill = Shape(area, "Fill", 0, 0, 0, thick, fillToken, thick / 2, "round_left");
            RectTransform slide = Box(rect, "Handle Area", 0, 0, w, h);
            head = Shape(slide, "Handle", 0, 0, knob.x, knob.y, AsoUI.PAL_TEXT, knob.x / 2);
            RectTransform handle = head.rectTransform;
            handle.pivot = new Vector2(0.5f, 0.5f);
            handle.anchorMin = new Vector2(0f, 0.5f);
            handle.anchorMax = new Vector2(0f, 0.5f);
            handle.anchoredPosition = Vector2.zero;
            handle.sizeDelta = knob;
            Image ring = Shape(handle, "State", -3, -3, knob.x + 6, knob.y + 6, AsoUI.PAL_LIT, knob.x / 2 + 3, "empty");
            Touch(rect);

            Slider slider = rect.gameObject.AddComponent<Slider>();
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            Swap(slider, ring, Sprite("field_ring"), Sprite("field_ring"));
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle;
            // The slider drives only the anchors along the bar, and only when its value changes.
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            fill.rectTransform.anchoredPosition = Vector2.zero;
            fill.rectTransform.sizeDelta = Vector2.zero;
            handle.anchorMin = new Vector2(0f, 0f);
            handle.anchorMax = new Vector2(0f, 1f);
            handle.sizeDelta = new Vector2(knob.x, knob.y - h);
            return slider;
        }

        public void Seek(Transform parent, float x, float y, float w, float h, float thick, Vector2 knob, float size)
        {
            RectTransform rect = Box(parent, "Seek", x, y, w, h);
            EventTrigger trigger = rect.gameObject.AddComponent<EventTrigger>();
            Listen(trigger, EventTriggerType.PointerDown, target, nameof(AsoUI._UI_SeekDown));
            Listen(trigger, EventTriggerType.PointerUp, target, nameof(AsoUI._UI_SeekUp));
            Slider slider = Slider(rect, "Seek", w, h, thick, AsoUI.PAL_LIT, knob, out Image track, out Image fill, out Image head);
            UnityEventTools.AddStringPersistentListener(slider.onValueChanged, target.SendCustomEvent, nameof(AsoUI._UI_SeekMove));

            bool low = h < 60;
            // Under the bar, because the A-B range is above it.
            float dot = low ? 8 : 10;
            Image pending = Shape(head.transform, "Pending", knob.x + 4, knob.y - dot, dot, dot, AsoUI.PAL_TEXT, dot / 2);
            pending.gameObject.SetActive(false);

            float line = low ? 2 : 3;
            float tick = line + 6;
            float top = h / 2 - knob.y / 2 - tick - (low ? 3 : 9);
            Image bracket = Shape(rect, "Range", 0, top, 100, tick, AsoUI.PAL_SOFT, 1, "ab_bracket");
            bracket.pixelsPerUnitMultiplier = 12 / line;
            float letters = top + tick / 2 - size * 0.6f;
            TextMeshProUGUI a = Text(rect, "A", 0, letters, size + 2, size * 1.2f, size, 600, AsoUI.PAL_SOFT, 2, "A");
            a.rectTransform.pivot = new Vector2(1f, 1f);
            TextMeshProUGUI b = Text(rect, "B", 0, letters, size + 2, size * 1.2f, size, 600, AsoUI.PAL_SOFT, 0, "B");

            // AsoUI makes it longer on both sides while nothing plays.
            track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            track.rectTransform.anchoredPosition = Vector2.zero;
            track.rectTransform.sizeDelta = new Vector2(0f, thick);

            ui.seekSlider[slot] = slider;
            ui.seekTrack[slot] = track;
            ui.seekFill[slot] = fill.gameObject;
            ui.seekHandle[slot] = head.gameObject;
            ui.seekDot[slot] = pending.gameObject;
            ui.seekBracket[slot] = bracket.rectTransform;
            ui.seekA[slot] = a.rectTransform;
            ui.seekB[slot] = b.rectTransform;
        }

        public void Volume(Transform parent, float x, float y, float w, float h, float thick, float knob)
        {
            RectTransform rect = Box(parent, "Volume", x, y, w, h);
            Slider slider = Slider(rect, "Volume", w, h, thick, AsoUI.PAL_SOFT, new Vector2(knob, knob), out _, out _, out _);
            slider.value = 1f;
            UnityEventTools.AddStringPersistentListener(slider.onValueChanged, target.SendCustomEvent, nameof(AsoUI._UI_VolumeMove));
            ui.volumeSlider[slot] = slider;
        }

        // A red dot and the word. x is the right edge.
        public void Live(Transform parent, float x, float y, float w, float h, float size)
        {
            RectTransform box = Box(parent, "Live", x - w, y, w, h);
            float dot = Round(size * 0.5f);
            Image image = Shape(box, "Dot", 0, (h - dot) / 2, dot, dot, AsoUI.PAL_LIVE, dot / 2);
            Fit(Text(box, "Label", 0, 0, w, h, size, 600, AsoUI.PAL_TEXT, 0, "", "ui.live"), Round(size * 0.75f), 2, image, dot, Round(size * 0.4f));
            ui.liveMark[slot] = box.gameObject;
            box.gameObject.SetActive(false);
        }

        // The whole row is the button; the ring shows on the switch.
        public void Switch(Transform parent, int w, string name, float x, float y, float width, float height, float trackX, float high, string method)
        {
            RectTransform rect = Box(parent, name, x, y, width, height);
            Touch(rect);
            Image track = Shape(rect, "Switch", trackX, (height - high) / 2, high * 1.75f, high, AsoUI.PAL_TRACK, high / 2);
            Image state = State(track.transform, 0, high / 2);
            Image head = Shape(track.transform, "Head", 4, 4, high - 8, high - 8, AsoUI.PAL_TEXT, (high - 8) / 2);
            Button button = Press(rect.gameObject, state, false, method, "field_ring", "field_ring");
            int i = slot * AsoUI.W_COUNT + w;
            ui.switchButton[i] = button;
            ui.switchTrack[i] = track;
            ui.switchHead[i] = head;
        }

        public void SwitchLabel(int w, TextMeshProUGUI label)
        {
            ui.switchLabel[slot * AsoUI.W_COUNT + w] = label;
        }

        // Shown while a request is on its way.
        public void SwitchDot(int w)
        {
            int i = slot * AsoUI.W_COUNT + w;
            RectTransform track = ui.switchTrack[i].rectTransform;
            float size = track.sizeDelta.y < 40 ? 8 : 10;
            ui.switchDot[i] = Shape(track, "Pending", -size - 8, (track.sizeDelta.y - size) / 2, size, size, AsoUI.PAL_TEXT, size / 2);
            ui.switchDot[i].enabled = false;
        }

        // reach is the height of the hit area where the drawing is lower.
        public void Stepper(Transform parent, int s, float x, float middle, float w, float h, float size, bool arrows, string method, float reach = 0)
        {
            int k = AsoUI.K_STEP + 2 * s;
            float hit = Mathf.Max(h, reach);
            RectTransform tray = Tray(parent, "Stepper", x, middle - h / 2, w, h);
            Look less = In(0, (h - hit) / 2, hit, hit, small ? 20 : 30, 0, 0, Dot);
            Look more = In(w - hit, (h - hit) / 2, hit, hit, small ? 20 : 30, 0, 0, Dot);
            less.box = new Rect(0, (hit - h) / 2, h, h);
            more.box = new Rect(hit - h, (hit - h) / 2, h, h);
            Button minus = Key(tray, k, "Less", less, arrows ? "chevron_left" : "minus", null, false, method + "Minus");
            Put(AsoUI.T_STEP + s, Fit(Text(tray, "Value", hit + 4, 0, w - 2 * hit - 8, h, size, 500, AsoUI.PAL_TEXT), 12, 1));
            Button plus = Key(tray, k + 1, "More", more, arrows ? "chevron_right" : "plus", null, false, method + "Plus");
            if (!phone) return;
            minus.GetComponent<Image>().raycastPadding = new Vector4(-4, -4, -4, -4);
            plus.GetComponent<Image>().raycastPadding = new Vector4(-4, -4, -4, -4);
        }

        // The word is the state, so its fill and weight say enough.
        public void Colours(Transform parent, float x, float middle, float w, float h, float size, float smallest)
        {
            RectTransform tray = Tray(parent, "Colours", x, middle - h / 2, w, h);
            string[] names = { "World", "Dark", "Light" };
            string[] keys = { "ui.value.world", "ui.value.dark", "ui.value.light" };
            string[] methods = { nameof(AsoUI._UI_ColoursWorld), nameof(AsoUI._UI_ColoursDark), nameof(AsoUI._UI_ColoursLight) };
            for (int i = 0; i < names.Length; i++) Written(Key(tray, AsoUI.K_COLOURS + i, names[i], In(i * w / 3, 0, w / 3, h, 0, size, smallest), null, keys[i], true, methods[i]));
        }

        // AsoUI writes this label itself, so the language bake has to leave it alone.
        public static Button Written(Button button)
        {
            AsoLocalizedText localized = button.GetComponentInChildren<AsoLocalizedText>(true);
            if (localized != null) UnityEngine.Object.DestroyImmediate(localized);
            return button;
        }

        // A row that opens a page. It lights up like a row of a list.
        public void Link(Transform parent, string name, float y, float w, float h, float pad, string method)
        {
            RectTransform hit = Box(parent, name, pad - 12, y + 1, w - 2 * (pad - 12), h - 2);
            Touch(hit);
            Press(hit.gameObject, State(hit, -2, radius), false, method);
            float icon = small ? 20 : 30;
            Icon(hit, "Icon", hit.sizeDelta.x - 12 - icon * 0.1875f, h / 2 - 1, icon, "chevron_right", AsoUI.PAL_SOFT);
        }

        // An outline is a place to type or paste in.
        public RectTransform Field(Transform parent, int f, string name, float x, float y, float w, float h, string icon, float size, float smallest, string hintKey, string focus)
        {
            bool low = h < 60;
            float pad = low ? 14 : 24;
            float iconSize = low ? 20 : 32;
            Image box = Shape(parent, name, x, y, w, h, AsoUI.PAL_TRACK, radius, "line", true);
            RectTransform rect = box.rectTransform;
            Image image = Icon(rect, "Icon", pad + iconSize / 2, h / 2, iconSize, icon, AsoUI.PAL_SOFT);
            float left = pad + iconSize + (low ? 12 : 16);
            float room = w - left - pad;

            RectTransform line = Box(rect, "Text", left, 0, room, h);
            Text text = line.gameObject.AddComponent<Text>();
            text.font = inputFont;
            text.material = material;
            text.fontSize = Mathf.RoundToInt(size);
            Paint(text, AsoUI.PAL_TEXT);
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;

            TextMeshProUGUI hint = Text(rect, "Hint", left, 0, room, h, size, 500, AsoUI.PAL_SOFT, 0, "https://", hintKey);
            Fit(hint, smallest);
            Image ring = Shape(rect, "Ring", 0, 0, w, h, AsoUI.PAL_LIT, radius, "field_ring");
            ring.enabled = false;

            if (f == AsoUI.F_SEARCH) ui.searchField[slot] = WordField(rect.gameObject, text);
            else ui.field[slot * AsoUI.F_COUNT + f] = LinkField(rect.gameObject, text, f == AsoUI.F_CURRENT);
            EventTrigger trigger = rect.gameObject.AddComponent<EventTrigger>();
            Listen(trigger, EventTriggerType.Select, target, focus);

            int i = slot * AsoUI.F_COUNT + f;
            ui.fieldRing[i] = ring;
            ui.fieldIcon[i] = image;
            ui.fieldHint[i] = hint.gameObject;
            return rect;
        }

        private VRCUrlInputField LinkField(GameObject host, Text text, bool readOnly)
        {
            VRCUrlInputField input = host.AddComponent<VRCUrlInputField>();
            input.transition = Selectable.Transition.None;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            input.textComponent = text;
            input.customCaretColor = true;
            input.caretColor = palette[AsoUI.PAL_LIT];
            input.caretWidth = 2;
            input.selectionColor = palette[AsoUI.PAL_SEL];
            input.readOnly = readOnly;
            if (!readOnly) UnityEventTools.AddStringPersistentListener(input.onValueChanged, target.SendCustomEvent, nameof(AsoUI._UI_LinkChanged));
            UnityEventTools.AddStringPersistentListener(input.onEndEdit, target.SendCustomEvent, nameof(AsoUI._UI_Blur));
            return input;
        }

        // The field for links is no InputField, so the two share no members for this.
        private InputField WordField(GameObject host, Text text)
        {
            InputField input = host.AddComponent<InputField>();
            input.transition = Selectable.Transition.None;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            input.textComponent = text;
            input.customCaretColor = true;
            input.caretColor = palette[AsoUI.PAL_LIT];
            input.caretWidth = 2;
            input.selectionColor = palette[AsoUI.PAL_SEL];
            UnityEventTools.AddStringPersistentListener(input.onValueChanged, target.SendCustomEvent, nameof(AsoUI._UI_SearchChanged));
            UnityEventTools.AddStringPersistentListener(input.onEndEdit, target.SendCustomEvent, nameof(AsoUI._UI_Blur));
            return input;
        }

        public RectTransform Group(Transform parent, string name, params int[] pages)
        {
            RectTransform group = Box(parent, name, 0, 0, ((RectTransform)parent).sizeDelta.x, ((RectTransform)parent).sizeDelta.y);
            Pages(group.gameObject, pages);
            return group;
        }

        public void Pages(GameObject group, params int[] pages)
        {
            int mask = 0;
            foreach (int page in pages) mask |= 1 << page;
            groups.Add(group);
            masks.Add(mask);
        }

        public void Tabs(Transform parent, int group, float x, float y, float h, float room, float size, float gap, float smallest, int[] pages, string[] keys)
        {
            int row = slot * 2 + group;
            new[] { x, room, gap, size, smallest }.CopyTo(ui.tabShape, row * 5);
            string[] methods = { nameof(AsoUI._UI_Tab0), nameof(AsoUI._UI_Tab1), nameof(AsoUI._UI_Tab2), nameof(AsoUI._UI_Tab3) };
            for (int t = 0; t < pages.Length; t++)
            {
                RectTransform rect = Box(parent, "Tab " + English(keys[t]), x, y, 100, h);
                Touch(rect);
                Button button = rect.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                UnityEventTools.AddStringPersistentListener(button.onClick, target.SendCustomEvent, methods[t]);
                int at = row * AsoUI.TABS_EACH + t;
                ui.tabRect[at] = rect;
                ui.tabLabel[at] = Text(rect, "Label", gap / 2, 0, 100, h, size, 500, AsoUI.PAL_SOFT, 0, English(keys[t]));
                ui.tabPage[at] = pages[t];
            }
            if (group == AsoUI.TABS_LIST) Put(AsoUI.T_QUEUE_COUNT, Text(parent, "Count", x, y, 60, h, size, 500, AsoUI.PAL_SOFT));
            ui.tabMark[row] = Shape(parent, "Tab Mark", x, y + h - (h < 70 ? 12 : 14), 40, 4, AsoUI.PAL_TEXT, 2).rectTransform;
        }

        // The arrow starts on the margin; its touch area reaches further left.
        public TextMeshProUGUI Header(Transform parent, float h, float y, float titleX, float w, float size, float countSize)
        {
            float icon = small ? 24 : 36;
            float margin = small ? 24 : 28;
            float middle = margin - 7.5f / 24f * icon + icon / 2;
            float half = Mathf.Min(h / 2, middle);
            Edge(parent, -1, "Back", middle - half, y, 2 * half, h, icon, half, "chevron_left", nameof(AsoUI._UI_Back));
            float count = small ? 100 : 130;
            if (countSize > 0) Put(AsoUI.T_LIST_COUNT, Fit(Text(parent, "Count", w - margin - count, y, count, h, countSize, 500, AsoUI.PAL_SOFT), Round(countSize * 0.75f), 2));
            // The title of a page also shows a refusal on the phone, which is longer than any title.
            float smallest = Round(size * (countSize > 0 ? 0.75f : 0.65f));
            return Fit(Text(parent, "Title", titleX, y, w - titleX - (countSize > 0 ? margin + count + 12 : 24), h, size, 600, AsoUI.PAL_TEXT), smallest);
        }

        // number: the column before the title. failed and status: the width of the word Failed and of the state of a player.
        public struct RowLook
        {
            public float pad, number, size, sub, failed, status, gap;
        }

        public void Pool(Transform parent, int kind, float y, float w, float pitch, int visible, int built, RowLook look, params int[] pages)
        {
            int pool = slot * 2 + kind;
            float margin = look.pad - 12;
            float width = w - 2 * margin;
            RectTransform group = Group(parent, kind == AsoUI.POOL_LIST ? "List" : "Pick List", pages);
            OwnCanvas(group, true);
            RectTransform view = Box(group, "View", margin, y, width, pitch * visible);
            view.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Box(view, "Content", 0, 0, width, pitch * visible);
            ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = pitch;
            scroll.decelerationRate = 0.05f;
            UnityEventTools.AddStringPersistentListener(scroll.onValueChanged, target.SendCustomEvent, kind == AsoUI.POOL_LIST ? nameof(AsoUI._UI_ScrollList) : nameof(AsoUI._UI_ScrollPick));
            ui.poolScroll[pool] = scroll;
            ui.poolPitch[pool] = pitch;
            ui.poolVisible[pool] = visible;
            if (kind == AsoUI.POOL_LIST) ui.listY[slot] = y;
            // In the middle between the fill of a row and the edge.
            float thumb = small ? 4 : 6;
            ui.poolThumb[pool] = Shape(group, "Thumb", w - (look.pad - 10 + thumb) / 2, y + 4, thumb, 40, AsoUI.PAL_TRACK, thumb / 2).rectTransform;
            for (int i = 0; i < built + 1; i++) rows.Add(Row(content, i, width, pitch, look));
            while (poolStart.Count < pool + 2) poolStart.Add(rows.Count);
            poolStart[pool + 1] = rows.Count;
        }

        private AsoUIRow Row(Transform parent, int index, float width, float pitch, RowLook look)
        {
            float height = pitch - 2;
            RectTransform body = Box(parent, "Row " + (index + 1), 0, index * pitch + 1, width, height);
            Touch(body);
            Image fill = Shape(body, "Fill", 0, 0, 1, 1, AsoUI.PAL_KEY, radius);
            Fill(fill.rectTransform);
            fill.rectTransform.offsetMin = new Vector2(2, 0);
            fill.rectTransform.offsetMax = new Vector2(-2, 0);
            fill.color = new Color(fill.color.r, fill.color.g, fill.color.b, 0f);
            AsoUIRow row = body.gameObject.AddUdonSharpComponent<AsoUIRow>();
            row.button = Press(body.gameObject, State(fill.transform, 0, radius), false, null);
            UnityEventTools.AddStringPersistentListener(row.button.onClick, UdonSharpEditorUtility.GetBackingUdonBehaviour(row).SendCustomEvent, nameof(AsoUIRow._UI_Press));

            row.ui = ui;
            row.body = body;
            row.fill = fill;
            row.leadIcon = Lined(Icon(body, "Lead Icon", 0, 0, Round(look.sub * 1.6f), "check", AsoUI.PAL_TEXT));
            row.leadText = Text(body, "Number", 12, 0, Mathf.Max(look.number - 8, 8), height, look.sub, 500, AsoUI.PAL_SOFT);
            row.titleLine = Round(look.size * 1.28f);
            row.subLine = Round(look.sub * 1.3f);
            row.title = Line(Plain(Text(body, "Title", 0, 0, 100, row.titleLine, look.size, 500, AsoUI.PAL_TEXT)));
            row.sub = Line(Plain(Text(body, "Second Line", 0, 0, 100, row.subLine, look.sub, 500, AsoUI.PAL_SOFT)));

            float tag = Round(look.sub * 1.65f);
            float dot = Round(look.sub * 0.5f);
            row.tagIcon = Lined(Icon(body, "Tag Icon", 0, 0, Round(look.sub * 1.25f), "subtitles", AsoUI.PAL_SOFT));
            row.tagDot = Lined(Shape(body, "Tag Dot", 0, 0, dot, dot, AsoUI.PAL_LIVE, dot / 2));
            row.tagText = Line(Shrinking(Text(body, "Tag", 0, 0, 40, tag, look.sub, 500, AsoUI.PAL_SOFT, 2), Round(look.sub * 0.75f)));

            float icon = pitch < 62 ? 20 : 30;
            row.chevron = Icon(body, "Opens", width - 12 - icon + icon * 0.8125f, height / 2, icon, "chevron_right", AsoUI.PAL_SOFT);
            row.statusIcon = Lined(Icon(body, "State Icon", 0, 0, Round(look.sub * 1.25f), "wait", AsoUI.PAL_SOFT));
            row.status = Line(Shrinking(Text(body, "State", 0, 0, 40, row.titleLine, look.sub, 500, AsoUI.PAL_SOFT, 2), 12));

            row.width = width;
            row.leadWidth = look.number;
            row.subSize = look.sub;
            row.languageWidth = Round(look.sub * 2.9f);
            row.liveWidth = Round(look.sub * 4.6f);
            row.failedWidth = look.failed;
            row.statusWidth = look.status;
            row.statusGap = look.gap;
            row.iconSize = icon;
            return row;
        }

        // Placed by the row, from its middle.
        private static Image Lined(Image image)
        {
            Middle(image.rectTransform, 0.5f);
            return image;
        }

        private static TextMeshProUGUI Line(TextMeshProUGUI text)
        {
            Middle(text.rectTransform, 0f);
            return text;
        }

        private static TextMeshProUGUI Shrinking(TextMeshProUGUI text, float smallest)
        {
            text.enableAutoSizing = true;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = smallest;
            return text;
        }

        public void Pick(int page, float top, float pitch, int visible, float size, float sub)
        {
            new[] { top, pitch, visible, size, sub }.CopyTo(ui.pickShape, (slot * AsoUI.PICK_COUNT + page) * 5);
        }

        public void Status(Transform parent, float x, float y, float w, float h, float size, float smallest, int align, float icon, float gap)
        {
            Image image = Icon(parent, "Status Icon", x + icon / 2, y + h / 2, icon, "warning", AsoUI.PAL_SOFT);
            // A failure that is too long at the smallest size takes a second line.
            Put(AsoUI.T_STATUS, Fit(Text(parent, "Status", x, y, w, h, size, 500, AsoUI.PAL_SOFT), smallest, align, image, icon, gap)).enableWordWrapping = true;
            ui.statusIcon[slot] = image;
        }

        public void StatusLong(Transform parent, float iconX, float iconY, float icon, float x, float y, float w, float size, float line)
        {
            Image image = Icon(parent, "Status Icon", iconX, iconY, icon, "warning", AsoUI.PAL_SOFT);
            Put(AsoUI.T_STATUS_LONG, TwoLines(parent, "Status Long", x, y, w, size, line, 500, AsoUI.PAL_SOFT));
            ui.statusLongIcon[slot] = image;
        }

        public TextMeshProUGUI Notice(Transform parent, string name, float x, float y, float w, float h, string icon, float iconSize, float gap, float size, int weight, float smallest, int token, int align, out Image image)
        {
            return IconAndText(parent, name, x, y, w, h, icon, iconSize, gap, token, size, weight, token, smallest, align, null, out image);
        }
    }
}
