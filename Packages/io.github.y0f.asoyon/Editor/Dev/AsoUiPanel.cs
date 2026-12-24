// asoyon by y0f (jonathan)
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
    // The parts a panel is made of, in canvas units from the top left, and the arrays of AsoUI they fill.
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
        private readonly Sprite trail;
        private readonly Font inputFont;
        private readonly TMP_FontAsset medium;
        private readonly TMP_FontAsset semibold;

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

        public AsoUiPanel(GameObject host, int layouts)
        {
            this.layouts = layouts;
            ui = host.AddUdonSharpComponent<AsoUI>();
            target = UdonSharpEditorUtility.GetBackingUdonBehaviour(ui);
            sprites = AssetDatabase.LoadAllAssetsAtPath(AsoUiAssets.SheetPath).OfType<Sprite>().ToDictionary(s => s.name);
            trail = AsoUiAssets.Load<Sprite>(AsoUiAssets.TrailPath);
            material = AsoUiAssets.Load<Material>(AsoUiAssets.MaterialPath);
            inputFont = AsoUiAssets.Load<Font>(AsoUiAssets.InputFontPath);
            medium = AsoUiAssets.LoadFont("Sans", "Medium");
            semibold = AsoUiAssets.LoadFont("Sans", "SemiBold");
            foreach (KeyValuePair<string, string> entry in AsoLocFiles.ReadLanguage(AsoLocFiles.LocalizationPath + "/" + AsoLocFiles.Reference)) english[entry.Key] = entry.Value;

            ui.palette = AsoPalette.Default();
            ui.icons = new[]
            {
                "play", "pause", "repeat_all", "repeat_one", "volume", "volume_low", "mute", "lock", "unlock", "resync", "follow", "fullscreen",
                "fullscreen_exit", "grant", "revoke", "warning", "wait", "link", "check",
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
            ui.seekTrail = new GameObject[layouts];
            ui.seekHandle = new GameObject[layouts];
            ui.seekDot = new GameObject[layouts];
            ui.seekBracket = new RectTransform[layouts];
            ui.seekA = new RectTransform[layouts];
            ui.seekB = new RectTransform[layouts];
            ui.liveBadge = new GameObject[layouts];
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
        }

        public void Begin(int layout)
        {
            slot = layout;
            phone = layouts > 1 && layout == AsoUI.LAYOUT_MOBILE;
        }

        public void End()
        {
            fitStart.Add(fitLabel.Count);
            groupStart.Add(groups.Count);
            while (poolStart.Count < (slot + 1) * 2 + 1) poolStart.Add(rows.Count);
        }

        public void Finish()
        {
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

        private Color Tone(int token)
        {
            return palette[token];
        }

        private static float Round(float value)
        {
            return (float)Math.Round(value);
        }

        // Boxes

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

        // Anchored in the middle of its parent's height.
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
            image.color = Tone(token);
            image.material = material;
            image.raycastTarget = pressable;
            return image;
        }

        public Image Icon(Transform parent, string name, float cx, float cy, float size, string sprite, int token)
        {
            RectTransform rect = Box(parent, name, cx - size / 2, cy - size / 2, size, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = Sprite(sprite);
            image.color = Tone(token);
            image.material = material;
            image.raycastTarget = false;
            return image;
        }

        // Text

        public TextMeshProUGUI Text(Transform parent, string name, float x, float y, float w, float h, float size, int weight, int token, int align = 0, string sample = "", string key = null)
        {
            // An ellipsis also hides a line that is taller than its box, and letters of a fallback font need more height.
            float more = Mathf.Max(0f, 1.8f * size - h) / 2;
            RectTransform rect = Box(parent, name, x, y - more, w, h + 2 * more);
            rect.gameObject.AddComponent<CanvasRenderer>();
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = weight >= 600 ? semibold : medium;
            text.fontSize = size;
            text.color = Tone(token);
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

        // Text on two lines, with the baseline where a browser puts it for the given line height.
        public TextMeshProUGUI TwoLines(Transform parent, string name, float x, float y, float w, float size, float line, int weight, int token)
        {
            TextMeshProUGUI text = Text(parent, name, x, y - (1.3f * size - line) / 2, w, 1.3f * size + line + 2, size, weight, token);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.enableWordWrapping = true;
            text.lineSpacing = (line / size - 1.3f) * 100f;
            return text;
        }

        // A name, a title or a link: it is shown as it is, also when it looks like a tag.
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

        // An icon and a text that stand together as one group.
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

        // Buttons

        private static void Listen(EventTrigger trigger, EventTriggerType type, UdonBehaviour target, string method)
        {
            EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
            UnityEventTools.AddStringPersistentListener(entry.callback, target.SendCustomEvent, method);
            trigger.triggers.Add(entry);
        }

        private Button Press(GameObject host, Image state, int style, string method, bool square = false)
        {
            Button button = host.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.targetGraphic = state;
            if (style == AsoUI.STYLE_PRIMARY || style == AsoUI.STYLE_STRONG)
            {
                state.sprite = Sprite("empty");
                state.color = Tone(AsoUI.PAL_TEXT);
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState { highlightedSprite = Sprite(square ? "hover_square" : "hover"), pressedSprite = Sprite(square ? "press_square" : "press") };
            }
            else
            {
                state.color = Color.white;
                button.colors = Tint();
            }
            if (method != null) UnityEventTools.AddStringPersistentListener(button.onClick, target.SendCustomEvent, method);
            return button;
        }

        private ColorBlock Tint()
        {
            Color rest = Tone(AsoUI.PAL_TEXT);
            rest.a = 0f;
            return new ColorBlock
            {
                normalColor = rest,
                selectedColor = rest,
                disabledColor = rest,
                highlightedColor = Tone(AsoUI.PAL_TEXT),
                pressedColor = Tone(AsoUI.PAL_ACCENT),
                colorMultiplier = 1f,
                fadeDuration = 0.06f,
            };
        }

        private Image State(Transform parent, float radius, string sprite)
        {
            RectTransform rect = Box(parent, "State", 0, 0, 1, 1);
            Fill(rect);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = Sprite(sprite);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 32f / radius;
            image.material = material;
            image.raycastTarget = false;
            image.GetComponent<CanvasRenderer>().cullTransparentMesh = true;
            return image;
        }

        public struct Look
        {
            public float x, y, w, h, icon, radius, size, smallest;
            public int style, extras;
            public string shape, glyph;
            public float glyphSize;
        }

        public static Look At(float x, float y, float w, float h, float icon, float radius, float size = 0, float smallest = 0, int style = AsoUI.STYLE_KEY, int extras = 0)
        {
            return new Look { x = x, y = y, w = w, h = h, icon = icon, radius = radius, size = size, smallest = smallest, style = style, extras = extras, shape = "round" };
        }

        // k is an AsoUI.K_* or -1 for a button that never changes. A label under the icon makes a tile, beside it a wide button.
        public Button Key(Transform parent, int k, string name, Look look, string icon, string key, bool wide, string method)
        {
            bool pink = look.style == AsoUI.STYLE_PRIMARY || look.style == AsoUI.STYLE_STRONG;
            int fillToken = look.style == AsoUI.STYLE_PRIMARY ? AsoUI.PAL_ACCENT : look.style == AsoUI.STYLE_STRONG ? AsoUI.PAL_PALE : AsoUI.PAL_KEY;
            int ink = pink ? AsoUI.PAL_INK : look.style == AsoUI.STYLE_GHOST ? AsoUI.PAL_SOFT : AsoUI.PAL_TEXT;
            int labelInk = pink ? AsoUI.PAL_INK : AsoUI.PAL_TEXT;
            Image fill = Shape(parent, name, look.x, look.y, look.w, look.h, fillToken, look.radius, look.shape, true);
            if (look.style == AsoUI.STYLE_GHOST) fill.color = new Color(fill.color.r, fill.color.g, fill.color.b, 0f);
            Transform body = fill.transform;
            string hover = look.shape == "round_left" ? "hover_left" : look.shape == "round_right" ? "hover_right" : look.shape == "square" ? "hover_square" : "hover";
            Image state = State(body, look.shape == "square" ? 12f : look.radius, hover);
            Button button = Press(fill.gameObject, state, look.style, method, look.shape == "square");

            Image image = null;
            TextMeshProUGUI glyph = null;
            TextMeshProUGUI label = null;
            if (wide)
            {
                float pad = look.h < 60 ? 8 : 12;
                if (icon != null) label = IconAndText(body, "Label", pad, 0, look.w - 2 * pad, look.h, icon, look.icon, pad, ink, look.size, 500, labelInk, look.smallest, 1, key, out image);
                else label = Fit(Text(body, "Label", pad, 0, look.w - 2 * pad, look.h, look.size, 500, labelInk, 0, "", key), look.smallest, 1);
            }
            else if (key != null || look.size > 0)
            {
                float line = Round(look.size * 1.28f);
                float iconSize = look.icon - 2;
                float top = Round((look.h - iconSize - 3 - line) / 2) - 3;
                if (icon != null) image = Icon(body, "Icon", look.w / 2, top + iconSize / 2, iconSize, icon, ink);
                else glyph = Text(body, "Glyph", 4, top, look.w - 8, iconSize, iconSize - 2, 600, ink, 1, look.glyph);
                label = Fit(Text(body, "Label", 8, top + iconSize + 3, look.w - 16, line, look.size, 500, labelInk, 0, "", key), look.smallest, 1);
            }
            else if (icon != null)
            {
                image = Icon(body, "Icon", look.w / 2, look.h / 2, look.icon, icon, ink);
            }
            else
            {
                glyph = Text(body, "Glyph", 4, 0, look.w - 8, look.h, look.glyphSize, 600, ink, 1, look.glyph);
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
                float width = look.h < 60 ? 20 : 32;
                float height = look.h < 60 ? 3 : 4;
                ui.keyMark[i] = Shape(body, "Mark", (look.w - width) / 2, look.h - height - (look.h < 60 ? 4 : 5), width, height, AsoUI.PAL_ACCENT, height / 2);
                ui.keyMark[i].enabled = false;
            }
            if ((look.extras & Dot) != 0)
            {
                float size = look.h < 60 ? 8 : 10;
                ui.keyDot[i] = Shape(body, "Pending", look.w - (look.h < 60 ? 14 : 20), look.h < 60 ? 6 : 10, size, size, AsoUI.PAL_TEXT, size / 2);
                ui.keyDot[i].enabled = false;
            }
            return button;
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

        // The four joined transport keys; the remote has three.
        public void Bank(Transform parent, float x, float y, float h, float[] widths, float icon, float radius)
        {
            string[] names = { "Previous", "Play", "Next", "Stop" };
            string[] icons = { "previous", "play", "next", "stop" };
            string[] methods = { nameof(AsoUI._UI_Previous), nameof(AsoUI._UI_Play), nameof(AsoUI._UI_Next), nameof(AsoUI._UI_Stop) };
            int[] keys = { AsoUI.K_PREVIOUS, AsoUI.K_PLAY, AsoUI.K_NEXT, AsoUI.K_STOP };
            for (int i = 0; i < widths.Length; i++)
            {
                bool play = i == 1;
                Look look = At(x, y, widths[i], h, icon + (play ? Mathf.Floor(icon / 5) : 0), radius, 0, 0, play ? AsoUI.STYLE_PRIMARY : AsoUI.STYLE_KEY, Dot);
                look.shape = i == 0 ? "round_left" : i == widths.Length - 1 ? "round_right" : "square";
                Key(parent, keys[i], names[i], look, icons[i], null, false, methods[i]);
                x += widths[i] + 2;
            }
        }

        public void SpeedBox(Transform parent, float x, float y, float w, float h, float size, float icon, float radius, float gap)
        {
            RectTransform box = Box(parent, "Speed Stepper", 0, 0, 0, 0);
            float key = Mathf.Min(h, (w - 3 * gap) * 0.225f);
            float value = w - 3 * key - 3 * gap;
            Hold(Key(box, AsoUI.K_SPEED_MINUS, "Slower", At(x, y, key, h, icon, radius), "minus", null, false, null), nameof(AsoUI._UI_SpeedMinus), nameof(AsoUI._UI_SpeedRelease));
            Put(AsoUI.T_SPEED, Fit(Text(box, "Value", x + key + gap, y, value, h, size, 600, AsoUI.PAL_TEXT, 0, "1.25\u00D7"), 14, 1));
            Hold(Key(box, AsoUI.K_SPEED_PLUS, "Faster", At(x + key + value + 2 * gap, y, key, h, icon, radius), "plus", null, false, null), nameof(AsoUI._UI_SpeedPlus), nameof(AsoUI._UI_SpeedRelease));
            Look reset = At(x + 2 * key + value + 3 * gap, y, key, h, icon, radius);
            reset.glyph = "1\u00D7";
            reset.glyphSize = size;
            Key(box, AsoUI.K_SPEED_RESET, "Normal Speed", reset, null, null, false, nameof(AsoUI._UI_SpeedReset));
            ui.speedBox[slot] = box.gameObject;
            box.gameObject.SetActive(false);
        }

        // Bars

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
            Image ring = Shape(handle, "State", -3, -3, knob.x + 6, knob.y + 6, AsoUI.PAL_TEXT, knob.x / 2 + 3, "field_ring");
            ring.color = Color.white;
            ring.GetComponent<CanvasRenderer>().cullTransparentMesh = true;

            Image touch = rect.gameObject.AddComponent<Image>();
            touch.sprite = Sprite("empty");
            touch.material = material;
            touch.color = new Color(1f, 1f, 1f, 0f);

            Slider slider = rect.gameObject.AddComponent<Slider>();
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.targetGraphic = ring;
            slider.colors = Tint();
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
            Slider slider = Slider(rect, "Seek", w, h, thick, AsoUI.PAL_ACCENT, knob, out Image track, out Image fill, out Image head);
            UnityEventTools.AddStringPersistentListener(slider.onValueChanged, target.SendCustomEvent, nameof(AsoUI._UI_SeekMove));

            // Under the bar, because the A-B range is above it.
            float dot = thick < 16 ? 8 : 10;
            Image pending = Shape(head.transform, "Pending", knob.x + 4, knob.y - dot, dot, dot, AsoUI.PAL_TEXT, dot / 2);
            pending.gameObject.SetActive(false);

            float cell = Mathf.Floor(thick / 4);
            RectTransform cells = Box(fill.transform, "Trail", 0, 0, 24 * cell, thick);
            cells.anchorMin = cells.anchorMax = cells.pivot = new Vector2(1f, 1f);
            cells.anchoredPosition = Vector2.zero;
            Image dither = cells.gameObject.AddComponent<Image>();
            dither.sprite = trail;
            dither.material = material;
            dither.color = Tone(AsoUI.PAL_TRAIL);
            dither.raycastTarget = false;

            float line = thick < 16 ? 3 : 4;
            float tick = line + 8;
            float top = h / 2 - thick / 2 - tick - (thick < 16 ? 6 : 8);
            Image bracket = Shape(rect, "Range", 0, top, 100, tick, AsoUI.PAL_TEXT, 1, "ab_bracket");
            bracket.pixelsPerUnitMultiplier = thick < 16 ? 4 : 3;
            TextMeshProUGUI a = Text(rect, "A", 0, top - size * 0.35f, size + 2, size * 1.2f, size, 600, AsoUI.PAL_TEXT, 2, "A");
            a.rectTransform.pivot = new Vector2(1f, 1f);
            TextMeshProUGUI b = Text(rect, "B", 0, top - size * 0.35f, size + 2, size * 1.2f, size, 600, AsoUI.PAL_TEXT, 0, "B");

            ui.seekSlider[slot] = slider;
            ui.seekTrack[slot] = track;
            ui.seekFill[slot] = fill.gameObject;
            ui.seekTrail[slot] = cells.gameObject;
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

        public void LiveBadge(Transform parent, float x, float y, float w, float h, float size, float smallest)
        {
            Image badge = Shape(parent, "Live", x, y, w, h, AsoUI.PAL_ACCENT, 6);
            Fit(Text(badge.transform, "Label", 4, 0, w - 8, h, size, 600, AsoUI.PAL_INK, 0, "", "ui.live"), smallest, 1);
            ui.liveBadge[slot] = badge.gameObject;
            badge.gameObject.SetActive(false);
        }

        // Rows of the settings

        // The whole row is the button; the ring shows on the switch.
        public void Switch(Transform parent, int w, string name, float x, float y, float width, float height, float trackX, float high, string method)
        {
            RectTransform rect = Box(parent, name, x, y, width, height);
            Image touch = rect.gameObject.AddComponent<Image>();
            touch.sprite = Sprite("empty");
            touch.material = material;
            touch.color = new Color(1f, 1f, 1f, 0f);
            Image track = Shape(rect, "Switch", trackX, (height - high) / 2, high * 1.75f, high, AsoUI.PAL_TRACK, high / 2);
            Image state = State(track.transform, high / 2, "hover");
            Image head = Shape(track.transform, "Head", 4, 4, high - 8, high - 8, AsoUI.PAL_TEXT, (high - 8) / 2);
            Button button = Press(rect.gameObject, state, AsoUI.STYLE_KEY, method);
            int i = slot * AsoUI.W_COUNT + w;
            ui.switchButton[i] = button;
            ui.switchTrack[i] = track;
            ui.switchHead[i] = head;
        }

        public void SwitchLabel(int w, TextMeshProUGUI label)
        {
            ui.switchLabel[slot * AsoUI.W_COUNT + w] = label;
        }

        // A dot beside the switch while a request is on its way.
        public void SwitchDot(int w)
        {
            int i = slot * AsoUI.W_COUNT + w;
            RectTransform track = ui.switchTrack[i].rectTransform;
            float size = track.sizeDelta.y < 40 ? 8 : 10;
            ui.switchDot[i] = Shape(track, "Pending", -size - 8, (track.sizeDelta.y - size) / 2, size, size, AsoUI.PAL_TEXT, size / 2);
            ui.switchDot[i].enabled = false;
        }

        public void Stepper(Transform parent, int s, float x, float middle, float w, float h, float size, bool arrows, float icon, string method)
        {
            int k = AsoUI.K_STEP + 2 * s;
            Look less = At(x, middle - h / 2, h, h, icon, 10, 0, 0, AsoUI.STYLE_KEY, Dot);
            Look more = At(x + w - h, middle - h / 2, h, h, icon, 10, 0, 0, AsoUI.STYLE_KEY, Dot);
            Button minus = Key(parent, k, "Less", less, arrows ? "chevron_left" : "minus", null, false, method + "Minus");
            Put(AsoUI.T_STEP + s, Fit(Text(parent, "Value", x + h + 4, middle - h / 2, w - 2 * h - 8, h, size, 500, AsoUI.PAL_TEXT), 12, 1));
            Button plus = Key(parent, k + 1, "More", more, arrows ? "chevron_right" : "plus", null, false, method + "Plus");
            if (!phone) return;
            minus.GetComponent<Image>().raycastPadding = new Vector4(-4, -4, -4, -4);
            plus.GetComponent<Image>().raycastPadding = new Vector4(-4, -4, -4, -4);
        }

        // A row that opens a page.
        public Button Link(Transform parent, int k, string name, float y, float w, float h, float pad, string icon, float iconSize, float iconShift, string method)
        {
            Look look = At(pad - 12, y + 1, w - 2 * (pad - 12), h - 2, iconSize, h < 60 ? 10 : 12, 0, 0, AsoUI.STYLE_GHOST);
            Button button = Key(parent, k, name, look, icon, null, false, method);
            RectTransform image = (RectTransform)button.transform.Find("Icon");
            image.anchoredPosition = new Vector2(look.w - 12 - iconSize * iconShift - iconSize / 2, image.anchoredPosition.y);
            return button;
        }

        // Link fields

        public void Field(Transform parent, int f, string name, float x, float y, float w, float h, float radius, float inset, string icon, float iconSize, float gap, float size, float smallest, string hintKey, string focus)
        {
            Image well = Shape(parent, name, x, y, w, h, AsoUI.PAL_WELL, radius, "round", true);
            RectTransform rect = well.rectTransform;
            Image image = Icon(rect, "Icon", inset + iconSize / 2, h / 2, iconSize, icon, AsoUI.PAL_SOFT);
            float left = inset + iconSize + gap;
            float room = w - left - (inset - (h < 60 ? 0 : 2));

            RectTransform line = Box(rect, "Text", left, 0, room, h);
            Text text = line.gameObject.AddComponent<Text>();
            text.font = inputFont;
            text.material = material;
            text.fontSize = Mathf.RoundToInt(size);
            text.color = Tone(AsoUI.PAL_TEXT);
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;

            TextMeshProUGUI hint = Text(rect, "Hint", left, 0, room, h, size, 500, AsoUI.PAL_SOFT, 0, "https://", hintKey);
            Fit(hint, smallest);
            Image ring = Shape(rect, "Ring", 0, 0, w, h, AsoUI.PAL_ACCENT, radius, "field_ring");
            ring.enabled = false;

            VRCUrlInputField input = rect.gameObject.AddComponent<VRCUrlInputField>();
            input.transition = Selectable.Transition.None;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            input.textComponent = text;
            input.customCaretColor = true;
            input.caretColor = Tone(AsoUI.PAL_ACCENT);
            input.caretWidth = 2;
            input.selectionColor = Tone(AsoUI.PAL_SEL);
            UnityEventTools.AddStringPersistentListener(input.onValueChanged, target.SendCustomEvent, nameof(AsoUI._UI_LinkChanged));
            UnityEventTools.AddStringPersistentListener(input.onEndEdit, target.SendCustomEvent, nameof(AsoUI._UI_Blur));
            EventTrigger trigger = rect.gameObject.AddComponent<EventTrigger>();
            Listen(trigger, EventTriggerType.Select, target, focus);

            int i = slot * AsoUI.F_COUNT + f;
            ui.field[i] = input;
            ui.fieldRing[i] = ring;
            ui.fieldIcon[i] = image;
            ui.fieldHint[i] = hint.gameObject;
        }

        // Pages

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
                Image touch = rect.gameObject.AddComponent<Image>();
                touch.sprite = Sprite("empty");
                touch.material = material;
                touch.color = new Color(1f, 1f, 1f, 0f);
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
            float wide = h < 70 ? 28 : 40;
            ui.tabMark[row] = Shape(parent, "Tab Mark", x, y + h - (h < 70 ? 12 : 14), wide, 4, AsoUI.PAL_ACCENT, 2).rectTransform;
        }

        // A back arrow and a title. The ink of the arrow starts on the margin; its touch area reaches further left.
        public TextMeshProUGUI Header(Transform parent, float h, float y, float titleX, float w, float size, float icon, float countSize)
        {
            float margin = icon < 30 ? 24 : 28;
            float middle = margin - 7.5f / 24f * icon + icon / 2;
            float half = Mathf.Min(h / 2, middle);
            Key(parent, -1, "Back", At(middle - half, y, 2 * half, h, icon, h < 60 ? 12 : 16, 0, 0, AsoUI.STYLE_GHOST), "chevron_left", null, false, nameof(AsoUI._UI_Back));
            float count = icon < 30 ? 100 : 130;
            if (countSize > 0) Put(AsoUI.T_LIST_COUNT, Fit(Text(parent, "Count", w - margin - count, y, count, h, countSize, 500, AsoUI.PAL_SOFT), Round(countSize * 0.75f), 2));
            return Fit(Text(parent, "Title", titleX, y, w - titleX - (countSize > 0 ? margin + count + 12 : 24), h, size, 600, AsoUI.PAL_TEXT), Round(size * 0.75f));
        }

        // Lists

        public struct RowLook
        {
            public float pad, number, size, sub, tag, status;
        }

        public void Pool(Transform parent, int kind, float y, float w, float pitch, int visible, int built, RowLook look, float barX, params int[] pages)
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
            ui.poolThumb[pool] = Shape(group, "Thumb", barX, y + 4, 4, 40, AsoUI.PAL_TRACK, 2).rectTransform;
            for (int i = 0; i < built + 1; i++) rows.Add(Row(content, i, width, pitch, look));
            while (poolStart.Count < pool + 2) poolStart.Add(rows.Count);
            poolStart[pool + 1] = rows.Count;
        }

        private AsoUIRow Row(Transform parent, int index, float width, float pitch, RowLook look)
        {
            float height = pitch - 2;
            float radius = pitch < 60 ? 10 : 12;
            Image fill = Shape(parent, "Row " + (index + 1), 0, index * pitch + 1, width, height, AsoUI.PAL_SEL, radius, "round", true);
            fill.color = new Color(fill.color.r, fill.color.g, fill.color.b, 0f);
            Transform body = fill.transform;
            AsoUIRow row = fill.gameObject.AddUdonSharpComponent<AsoUIRow>();
            Button button = Press(fill.gameObject, State(body, radius, "hover"), AsoUI.STYLE_KEY, null);
            UnityEventTools.AddStringPersistentListener(button.onClick, UdonSharpEditorUtility.GetBackingUdonBehaviour(row).SendCustomEvent, nameof(AsoUIRow._UI_Press));

            row.ui = ui;
            row.body = fill.rectTransform;
            row.fill = fill;
            row.bar = Shape(body, "Playing", 0, 10, 4, height - 20, AsoUI.PAL_ACCENT, 2);
            row.leadIcon = Icon(body, "Lead Icon", 21, height / 2, Round(look.sub * 1.35f), "check", AsoUI.PAL_SOFT);
            Middle(row.leadIcon.rectTransform, 0.5f);
            row.leadText = Text(body, "Number", 12, 0, Mathf.Max(look.number - 8, 8), height, look.sub, 500, AsoUI.PAL_SOFT);
            row.titleLine = Round(look.size * 1.28f);
            row.subLine = Round(look.sub * 1.3f);
            row.title = Plain(Text(body, "Title", 12 + look.number, 0, 100, row.titleLine, look.size, 500, AsoUI.PAL_TEXT));
            Middle(row.title.rectTransform, 0f);
            row.sub = Plain(Text(body, "Second Line", 12 + look.number, 0, 100, row.subLine, look.sub, 500, AsoUI.PAL_SOFT));
            Middle(row.sub.rectTransform, 0f);

            float tagHeight = Round(look.sub * 1.65f);
            row.tagFill = Shape(body, "Tag", 0, 0, Mathf.Max(look.tag, 10), tagHeight, AsoUI.PAL_KEY, 6);
            Middle(row.tagFill.rectTransform, 0f);
            float tagIcon = Round(look.sub * 1.2f);
            row.tagIcon = Icon(row.tagFill.transform, "Icon", tagIcon / 2, tagHeight / 2, tagIcon, "subtitles", AsoUI.PAL_SOFT);
            Middle(row.tagIcon.rectTransform, 0f);
            row.tagText = Text(row.tagFill.transform, "Label", 0, 0, 40, tagHeight, look.sub - 1, 600, AsoUI.PAL_SOFT);
            row.tagText.enableAutoSizing = true;
            row.tagText.fontSizeMax = look.sub - 1;
            row.tagText.fontSizeMin = Round(look.sub * 0.75f);
            Middle(row.tagText.rectTransform, 0f);

            float icon = pitch < 60 ? 20 : 30;
            row.chevron = Icon(body, "Opens", width - 12 - icon + icon * 0.8125f, height / 2, icon, "chevron_right", AsoUI.PAL_SOFT);
            float mark = Round(look.sub * 1.5f);
            row.granted = Icon(body, "May Control", 0, height / 2, mark, "grant", AsoUI.PAL_ACCENT);
            Middle(row.granted.rectTransform, 0.5f);
            row.status = Text(body, "State", width - 12 - look.status, 0, Mathf.Max(look.status, 10), height, look.sub, 500, AsoUI.PAL_SOFT, 2);
            row.status.enableAutoSizing = true;
            row.status.fontSizeMax = look.sub;
            row.status.fontSizeMin = 12;
            Middle(row.status.rectTransform, 0f);

            row.width = width;
            row.textLeft = 12 + look.number;
            row.leadWidth = look.number;
            row.tagWidth = look.tag;
            row.tagWideWidth = look.tag + (look.sub < 16 ? 4 : 12);
            row.statusWidth = look.status;
            row.iconSize = icon;
            row.tagGap = Round(look.sub * 0.35f);
            return row;
        }

        public void Pick(int page, float top, float pitch, int visible, float size, float sub)
        {
            new[] { top, pitch, visible, size, sub }.CopyTo(ui.pickShape, (slot * AsoUI.PICK_COUNT + page) * 5);
        }

        // Status line. With an icon the VR panel has room for two lines.

        public void Status(Transform parent, float x, float y, float w, float h, float size, float smallest, int align, float icon, float gap)
        {
            Image image = Icon(parent, "Status Icon", x + icon / 2, y + h / 2, icon, "warning", AsoUI.PAL_SOFT);
            Put(AsoUI.T_STATUS, Fit(Text(parent, "Status", x, y, w, h, size, 500, AsoUI.PAL_SOFT), smallest, align, image, icon, gap));
            ui.statusIcon[slot] = image;
        }

        public void StatusLong(Transform parent, float iconX, float iconY, float icon, float x, float y, float w, float size, float line)
        {
            Image image = Icon(parent, "Status Icon", iconX, iconY, icon, "warning", AsoUI.PAL_SOFT);
            Put(AsoUI.T_STATUS_LONG, TwoLines(parent, "Status Long", x, y, w, size, line, 500, AsoUI.PAL_SOFT));
            ui.statusLongIcon[slot] = image;
        }

        public TextMeshProUGUI Notice(Transform parent, string name, float x, float y, float w, float h, string icon, float iconSize, float gap, float size, float smallest, int token, out Image image)
        {
            return IconAndText(parent, name, x, y, w, h, icon, iconSize, gap, token, size, 500, token, smallest, 0, null, out image);
        }
    }
}
