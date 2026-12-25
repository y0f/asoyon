// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UdonSharp;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDKBase;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Runs the scene processor on a temporary copy of the player and reads the values it writes.
    public static class AsoBakePreview
    {
        private const int Shown = 6;

        public static List<KeyValuePair<string, string>> Of(UdonSharpBehaviour behaviour)
        {
            AsoConfig config = behaviour.GetComponentInParent<AsoConfig>(true);
            if (config == null) return new List<KeyValuePair<string, string>>();

            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject copy = Clone(config.gameObject, scene);
                AsoConfig copied = copy.GetComponent<AsoConfig>();
                foreach (AsoScreen screen in Outside<AsoScreen>(config, screen => screen.config)) Clone(screen.gameObject, scene).GetComponent<AsoScreen>().config = copied;
                foreach (AsoSpeaker speaker in Outside<AsoSpeaker>(config, speaker => speaker.config)) Clone(speaker.gameObject, scene).GetComponent<AsoSpeaker>().config = copied;
                foreach (AsoUI panel in Outside<AsoUI>(config, PlayerOf)) Clone(panel.gameObject, scene).GetComponent<AsoUI>().player = copy.GetComponentInChildren<AsoPlayer>(true);
                if (config.gameObject.scene.IsValid())
                {
                    foreach (AsoLoadScheduler scheduler in AsoSceneProcessor.InScene<AsoLoadScheduler>(config.gameObject.scene).Take(1)) Clone(scheduler.gameObject, scene);
                }
                Component twin = Twin(config.transform, behaviour, copy.transform);
                AsoSceneProcessor.Process(scene, AsoSceneProcessor.MobileTarget);
                return Read(twin);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        public static List<KeyValuePair<string, string>> Read(Component behaviour)
        {
            List<KeyValuePair<string, string>> values = new List<KeyValuePair<string, string>>();
            foreach (FieldInfo field in behaviour.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (field.IsDefined(typeof(UdonSyncedAttribute)) || field.IsDefined(typeof(NonSerializedAttribute)) || field.DeclaringType == typeof(UdonSharpBehaviour)) continue;
                values.Add(new KeyValuePair<string, string>(field.Name, Text(field.GetValue(behaviour))));
            }
            return values;
        }

        private static GameObject Clone(GameObject source, Scene scene)
        {
            GameObject copy = Object.Instantiate(source);
            copy.name = source.name;
            SceneManager.MoveGameObjectToScene(copy, scene);
            return copy;
        }

        private static AsoConfig PlayerOf(AsoUI panel)
        {
            return panel.player != null ? panel.player.GetComponentInParent<AsoConfig>(true) : null;
        }

        private static IEnumerable<T> Outside<T>(AsoConfig config, Func<T, AsoConfig> reference) where T : Component
        {
            if (!config.gameObject.scene.IsValid()) return new T[0];
            return AsoSceneProcessor.InScene<T>(config.gameObject.scene)
                .Where(item => !item.transform.IsChildOf(config.transform) && AsoConfigEditor.Owner(item, reference(item)) == config).ToArray();
        }

        private static Component Twin(Transform root, Component item, Transform copy)
        {
            Transform at = item.transform;
            List<int> path = new List<int>();
            for (; at != root; at = at.parent) path.Add(at.GetSiblingIndex());
            for (int i = path.Count - 1; i >= 0; i--) copy = copy.GetChild(path[i]);
            return copy.GetComponent(item.GetType());
        }

        private static string Text(object value)
        {
            if (value == null) return "none";
            if (value is Object item) return item != null ? item.name + " (" + item.GetType().Name + ")" : "none";
            if (value is VRCUrl url) return url.Get().Length > 0 ? url.Get() : "empty";
            if (value is string text) return text.Length > 0 ? text : "empty";
            if (value is IFormattable number) return number.ToString(null, CultureInfo.InvariantCulture);
            if (!(value is IEnumerable list)) return value.ToString();
            List<string> parts = list.Cast<object>().Select(Text).ToList();
            if (parts.Count == 0) return "empty list";
            string joined = string.Join(", ", parts.Take(Shown));
            return parts.Count > Shown ? parts.Count + ": " + joined + ", ..." : joined;
        }
    }
}
