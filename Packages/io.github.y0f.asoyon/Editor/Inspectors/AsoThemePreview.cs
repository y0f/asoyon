// asoyon by y0f (jonathan)
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    // A small control bar in the colours of a theme.
    public static class AsoThemePreview
    {
        private static GUIStyle label;

        public static void Draw(Color[] palette, bool dark, AsoCornerStyle corners)
        {
            Rect area = EditorGUILayout.GetControlRect(false, 104f);
            if (Event.current.type != EventType.Repaint) return;
            float round = corners == AsoCornerStyle.Square ? 0.25f : corners == AsoCornerStyle.Round ? 1.65f : 1f;

            Box(area, palette[AsoUI.PAL_PANEL], 10f * round);
            Rect play = new Rect(area.x + 10f, area.y + 10f, 36f, 36f);
            Box(play, palette[AsoUI.PAL_ACCENT], 6f * round);
            Text(play, "Play", palette[AsoUI.PAL_INK], TextAnchor.MiddleCenter, 10);
            Text(new Rect(play.xMax + 10f, area.y + 8f, area.width - 150f, 18f), "Night ferry", palette[AsoUI.PAL_TEXT], TextAnchor.MiddleLeft, 13);
            Text(new Rect(play.xMax + 10f, area.y + 26f, area.width - 150f, 16f), "1:24 / 3:58", palette[AsoUI.PAL_SOFT], TextAnchor.MiddleLeft, 11);
            Rect add = new Rect(area.xMax - 80f, area.y + 14f, 70f, 26f);
            Box(add, palette[AsoUI.PAL_PALE], 6f * round);
            Text(add, "Add", palette[dark ? AsoUI.PAL_INK : AsoUI.PAL_TEXT], TextAnchor.MiddleCenter, 11);

            Rect track = new Rect(area.x + 10f, area.y + 54f, area.width - 20f, 6f);
            Box(track, palette[AsoUI.PAL_TRACK], 3f);
            Box(new Rect(track.x, track.y, track.width * 0.35f, track.height), palette[AsoUI.PAL_ACCENT], 3f);

            float third = (area.width - 32f) / 3f;
            Row(new Rect(area.x + 10f, area.y + 68f, third, 26f), palette[AsoUI.PAL_NOW], "Playing", palette[AsoUI.PAL_NOWTEXT], round);
            Row(new Rect(area.x + 16f + third, area.y + 68f, third, 26f), palette[AsoUI.PAL_SEL], "Selected", palette[AsoUI.PAL_TEXT], round);
            Row(new Rect(area.x + 22f + third * 2f, area.y + 68f, third, 26f), palette[AsoUI.PAL_KEY], "Off", palette[AsoUI.PAL_OFF], round);
        }

        private static void Row(Rect rect, Color fill, string text, Color color, float round)
        {
            Box(rect, fill, 5f * round);
            Text(new Rect(rect.x + 8f, rect.y, rect.width - 16f, rect.height), text, color, TextAnchor.MiddleLeft, 11);
        }

        private static void Box(Rect rect, Color color, float radius)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, Mathf.Min(radius, rect.height / 2f));
        }

        private static void Text(Rect rect, string text, Color color, TextAnchor anchor, int size)
        {
            if (label == null) label = new GUIStyle(EditorStyles.label) { clipping = TextClipping.Clip };
            label.alignment = anchor;
            label.fontSize = size;
            label.normal.textColor = color;
            label.hover.textColor = color;
            GUI.Label(rect, text, label);
        }
    }
}
