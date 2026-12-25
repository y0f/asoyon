// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    // Shared controls of the asoyon inspectors. Built from Unity's styles to follow the light and dark skin.
    public static class AsoGui
    {
        private static GUIStyle help;
        private static GUIStyle title;
        private static GUIStyle box;
        private static GUIStyle detailed;
        private static GUIStyle foldout;
        private static GUIStyle credit;
        private static bool dark;

        // Rebuilt when the editor skin changes, because a style keeps the colours it was made with.
        private static void Styles()
        {
            if (help != null && dark == EditorGUIUtility.isProSkin) return;
            dark = EditorGUIUtility.isProSkin;
            help = new GUIStyle(EditorStyles.wordWrappedMiniLabel) { padding = new RectOffset(2, 2, 0, 4) };
            Color color = EditorStyles.label.normal.textColor;
            color.a = 0.75f;
            help.normal.textColor = color;
            detailed = new GUIStyle(help) { padding = new RectOffset(2, 2, 3, 0), wordWrap = false };
            title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14 };
            box = new GUIStyle(EditorStyles.helpBox) { padding = new RectOffset(6, 6, 6, 6) };
            foldout = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
            credit = new GUIStyle(EditorStyles.miniLabel);
            color.a = 0.5f;
            credit.normal.textColor = credit.hover.textColor = credit.active.textColor = color;
        }

        public static GUIStyle HelpStyle
        {
            get
            {
                Styles();
                return help;
            }
        }

        // Unity's default label width cuts off words in a narrow inspector.
        // Part of a window must pass labelWidth, because currentViewWidth is the whole window.
        public static void Title(string name, string text, float labelWidth = 0f)
        {
            EditorGUIUtility.labelWidth = labelWidth > 0f ? labelWidth : Mathf.Max(EditorGUIUtility.currentViewWidth * 0.48f - 10f, 120f);
            Styles();
            EditorGUILayout.LabelField(name, title, GUILayout.Height(20));
            Help(text);
        }

        public static void Section(string name, string text = null)
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField(name, EditorStyles.boldLabel);
            if (text != null) Help(text);
        }

        public static void Help(string text)
        {
            EditorGUILayout.LabelField(text, HelpStyle);
        }

        public static void Field(SerializedObject data, string path, string label, string tooltip)
        {
            EditorGUILayout.PropertyField(data.FindProperty(path), new GUIContent(label, tooltip), true);
        }

        // Unity would draw a VRCUrl, a class with one string, as a foldout.
        public static void Url(SerializedObject data, string path, string label, string tooltip)
        {
            Url(EditorGUILayout.GetControlRect(), data.FindProperty(path), new GUIContent(label, tooltip));
        }

        public static void Url(Rect rect, SerializedProperty url, GUIContent label)
        {
            SerializedProperty text = url.FindPropertyRelative("url");
            EditorGUI.BeginProperty(rect, label, text);
            EditorGUI.BeginChangeCheck();
            string value = EditorGUI.DelayedTextField(rect, label, text.stringValue);
            if (EditorGUI.EndChangeCheck()) text.stringValue = value.Trim();
            EditorGUI.EndProperty();
        }

        public static void Choice(SerializedObject data, string path, string label, string tooltip, string[] names, int[] values)
        {
            SerializedProperty property = data.FindProperty(path);
            GUIContent[] options = Array.ConvertAll(names, name => new GUIContent(name));
            if (Array.IndexOf(values, property.intValue) < 0)
            {
                ArrayUtility.Add(ref options, new GUIContent(property.intValue.ToString()));
                ArrayUtility.Add(ref values, property.intValue);
            }
            EditorGUILayout.IntPopup(property, options, values, new GUIContent(label, tooltip));
        }

        public static void Note(string message, MessageType type, string button = null, Action action = null)
        {
            Styles();
            using (new EditorGUILayout.HorizontalScope(box))
            {
                string icon = type == MessageType.Error ? "console.erroricon" : type == MessageType.Warning ? "console.warnicon" : "console.infoicon";
                GUILayout.Label(EditorGUIUtility.IconContent(icon), GUILayout.Width(32), GUILayout.Height(32));
                GUILayout.Label(message, EditorStyles.wordWrappedLabel);
                if (button != null && GUILayout.Button(button, GUILayout.Width(Mathf.Max(GUI.skin.button.CalcSize(new GUIContent(button)).x + 8f, 80f)), GUILayout.Height(24)))
                {
                    action();
                    // The layout of this event does not match the changed scene.
                    GUIUtility.ExitGUI();
                }
            }
        }

        public static bool Foldout(string key, string label)
        {
            Styles();
            bool open = SessionState.GetBool(key, false);
            EditorGUILayout.Space(2);
            bool now = EditorGUI.Foldout(EditorGUILayout.GetControlRect(), open, label, true, foldout);
            if (now != open) SessionState.SetBool(key, now);
            return now;
        }

        // The last line of every asoyon inspector and window.
        public static void Credit()
        {
            Styles();
            GUILayout.Space(4);
            if (GUILayout.Button(new GUIContent(AsoAssets.Credit, AsoAssets.Home), credit, GUILayout.ExpandWidth(false))) Application.OpenURL(AsoAssets.Home);
            EditorGUIUtility.AddCursorRect(GUILayoutUtility.GetLastRect(), MouseCursor.Link);
        }

        public static void ObjectRow(Component item, string detail)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent(item.gameObject.name, "Select this object"), EditorStyles.linkLabel, GUILayout.ExpandWidth(false)))
                {
                    Selection.activeObject = item.gameObject;
                    EditorGUIUtility.PingObject(item);
                }
                Styles();
                GUILayout.Label(detail, detailed);
            }
        }
    }
}
