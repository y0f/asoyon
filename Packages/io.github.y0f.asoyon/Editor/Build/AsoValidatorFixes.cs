// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.Udon;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // The fixes behind the validator buttons. Every scene change must support undo.
    public static class AsoValidatorFixes
    {
        private const string Name = "Fix an asoyon problem";
        private const string Backing = "_udonSharpBackingUdonBehaviour";

        public static void Change(Object target, Action change)
        {
            Undo.RecordObject(target, Name);
            change();
            EditorUtility.SetDirty(target);
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        // For components and assets whose type is known only by name.
        public static void Set(Object target, string field, object value)
        {
            SerializedObject data = new SerializedObject(target);
            SerializedProperty property = data.FindProperty(field);
            if (property == null) return;
            if (value is bool on) property.boolValue = on;
            else property.objectReferenceValue = (Object)value;
            data.ApplyModifiedProperties();
        }

        public static void Empty(Object target, string list)
        {
            SerializedObject data = new SerializedObject(target);
            data.FindProperty(list).ClearArray();
            data.ApplyModifiedProperties();
        }

        public static void Remove(MonoBehaviour behaviour)
        {
            if (behaviour is UdonSharpBehaviour udon) UdonSharpUndo.DestroyImmediate(udon);
            else Undo.DestroyObjectImmediate(behaviour);
        }

        public static void Activate(Transform item)
        {
            for (Transform at = item; at != null; at = at.parent)
            {
                GameObject target = at.gameObject;
                if (!target.activeSelf) Change(target, () => target.SetActive(true));
            }
        }

        public static void MakeTriggers(Collider[] colliders)
        {
            foreach (Collider collider in colliders)
            {
                Change(collider, () =>
                {
                    // Unity refuses a trigger on a mesh collider that is not convex.
                    if (collider is MeshCollider mesh) mesh.convex = true;
                    collider.isTrigger = true;
                });
            }
        }

        public static void Open(AsoConfig config, AsoConfigTab tab)
        {
            AsoConfigEditor.Tab = tab;
            Selection.activeObject = config.gameObject;
        }

        public static void Open(AsoPlaylist list, int row)
        {
            Selection.activeObject = list.gameObject;
            // The inspector of the new selection does not exist until after this event.
            EditorApplication.delayCall += () =>
            {
                foreach (UnityEditor.Editor editor in ActiveEditorTracker.sharedTracker.activeEditors)
                {
                    if (editor is AsoPlaylistEditor playlist && playlist.target == list) playlist.Open(row);
                }
                InternalEditorUtility.RepaintAllViews();
            };
        }

        public static void Restore(AsoConfig config, UdonSharpBehaviour[] dead)
        {
            foreach (UdonSharpBehaviour script in dead)
            {
                // An emptied reference is a prefab override and would come back with the script.
                SerializedProperty reference = new SerializedObject(script).FindProperty(Backing);
                if (reference.prefabOverride) PrefabUtility.RevertPropertyOverride(reference, InteractionMode.UserAction);
                if (UdonSharpEditorUtility.GetBackingUdonBehaviour(script) != null) continue;
                UdonSharpProgramAsset program = UdonSharpEditorUtility.GetUdonSharpProgramAsset(script);
                foreach (UdonBehaviour left in script.GetComponents<UdonBehaviour>().Where(udon => udon.programSource == program)) Undo.DestroyObjectImmediate(left);
                Undo.DestroyObjectImmediate(script);
            }
            Restore(config, new AsoPlayerParts(config).Missing.Select(missing => missing.Substring(0, missing.IndexOf(" (", StringComparison.Ordinal))).Distinct().ToArray());
        }

        // Restores objects and components from asoyon.prefab. Existing ones stay unchanged.
        public static void Restore(AsoConfig config, params string[] paths)
        {
            GameObject fresh = (GameObject)PrefabUtility.InstantiatePrefab(AsoAssets.Load<GameObject>(AsoMenuSetup.PrefabPath), config.gameObject.scene);
            PrefabUtility.UnpackPrefabInstance(fresh, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            Undo.RegisterCreatedObjectUndo(fresh, Name);
            try
            {
                foreach (string path in paths)
                {
                    Transform source = fresh.transform.Find(path);
                    // Already moved by an earlier path, together with its parent.
                    if (source == null) continue;
                    Revert(config.gameObject, path);
                    Rename(config.transform, source, path);
                    Transform present = config.transform.Find(path);
                    if (present != null) AddMissing(source, present.gameObject);
                    else Take(config.transform, fresh.transform, path);
                }
            }
            finally
            {
                // Never leave a second player in the scene.
                Undo.DestroyObjectImmediate(fresh);
            }
        }

        // Reverting removed prefab parts keeps their identity, so other references to them work again.
        private static void Revert(GameObject root, string path)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(root)) return;
            GameObject instance = PrefabUtility.GetOutermostPrefabInstanceRoot(root);
            foreach (UnityEditor.SceneManagement.RemovedGameObject removed in PrefabUtility.GetRemovedGameObjects(instance))
            {
                // The prefab instance may be a whole room that contains other players.
                Transform parent = removed.parentOfRemovedGameObjectInInstance.transform;
                if (!parent.IsChildOf(root.transform)) continue;
                string at = parent == root.transform ? removed.assetGameObject.name : AnimationUtility.CalculateTransformPath(parent, root.transform) + "/" + removed.assetGameObject.name;
                // Only InteractionMode.UserAction supports undo.
                if (path == at || path.StartsWith(at + "/", StringComparison.Ordinal)) removed.Revert(InteractionMode.UserAction);
            }
            Transform holder = root.transform.Find(path);
            if (holder == null) return;
            // UdonBehaviours first: a script restored before its UdonBehaviour keeps an empty reference to it and does not run.
            foreach (UnityEditor.SceneManagement.RemovedComponent removed in PrefabUtility.GetRemovedComponents(instance).Where(removed => removed.containingInstanceGameObject == holder.gameObject).OrderBy(removed => removed.assetComponent is UdonBehaviour ? 0 : 1))
            {
                removed.Revert(InteractionMode.UserAction);
            }
        }

        // Finds the needed object under another name, or in a renamed container, and renames it back.
        private static void Rename(Transform root, Transform source, string path)
        {
            UdonSharpBehaviour wanted = source.GetComponent<UdonSharpBehaviour>();
            if (wanted == null || root.Find(path) != null) return;
            string[] names = path.Split('/');
            foreach (Component present in root.GetComponentsInChildren(wanted.GetType(), true))
            {
                List<Transform> line = new List<Transform>();
                for (Transform at = present.transform; at != root; at = at.parent) line.Insert(0, at);
                if (line.Count != names.Length) continue;
                Transform[] named = names.Select((name, i) => root.Find(string.Join("/", names.Take(i + 1)))).ToArray();
                if (line.Where((item, i) => named[i] != null && named[i] != item).Any()) continue;
                for (int i = 0; i < names.Length; i++)
                {
                    GameObject target = line[i].gameObject;
                    string name = names[i];
                    if (target.name != name) Change(target, () => target.name = name);
                }
                return;
            }
        }

        private static void Take(Transform root, Transform fresh, string path)
        {
            Transform parent = root;
            string at = "";
            foreach (string name in path.Split('/'))
            {
                at = at.Length == 0 ? name : at + "/" + name;
                Transform present = parent.Find(name);
                if (present != null)
                {
                    parent = present;
                    continue;
                }
                Transform source = fresh.Find(at);
                Vector3 position = source.localPosition, scale = source.localScale;
                Quaternion rotation = source.localRotation;
                Undo.SetTransformParent(source, parent, Name);
                source.localPosition = position;
                source.localRotation = rotation;
                source.localScale = scale;
                return;
            }
        }

        private static void AddMissing(Transform source, GameObject target)
        {
            foreach (Component part in source.GetComponents<Component>())
            {
                // UdonSharpUndo.AddComponent adds the UdonBehaviour.
                if (part is Transform || part is UdonBehaviour || target.GetComponent(part.GetType()) != null) continue;
                if (part is UdonSharpBehaviour)
                {
                    UdonSharpUndo.AddComponent(target, part.GetType());
                    continue;
                }
                Component added = Undo.AddComponent(target, part.GetType());
                // Null when another component already added it.
                if (added == null) added = target.GetComponent(part.GetType());
                EditorUtility.CopySerialized(part, added);
            }
        }

        public static void AddSpeakers(AsoConfig config, AsoSpeakerBackends backend)
        {
            string[] paths = backend == AsoSpeakerBackends.Unity ? new[] { "Audio/Center" } : new[] { "Audio/Left", "Audio/Right" };
            Restore(config, paths);
            foreach (string path in paths)
            {
                AsoSpeaker speaker = config.transform.Find(path).GetComponent<AsoSpeaker>();
                Change(speaker, () =>
                {
                    speaker.backends |= backend;
                    speaker.config = config;
                });
            }
        }

        public static void MergeSchedulers(AsoLoadScheduler[] all)
        {
            // Prefer the one the setup made, which has no parent that may be deleted later.
            AsoLoadScheduler kept = all.OrderBy(item => item.transform.parent == null ? 0 : 1).ThenBy(item => item.name == AsoMenuSetup.SchedulerName ? 0 : 1).ThenBy(item => item.gameObject.activeInHierarchy ? 0 : 1).First();
            foreach (AsoLoadScheduler extra in all.Where(item => item != kept))
            {
                Repoint(kept.gameObject.scene, extra, kept);
                Repoint(kept.gameObject.scene, UdonSharpEditorUtility.GetBackingUdonBehaviour(extra), UdonSharpEditorUtility.GetBackingUdonBehaviour(kept));
                GameObject holder = extra.gameObject;
                bool alone = holder.transform.childCount == 0 && holder.GetComponents<Component>().All(part => part is Transform || part == extra || part == UdonSharpEditorUtility.GetBackingUdonBehaviour(extra));
                if (alone && !PrefabUtility.IsPartOfPrefabInstance(holder)) Undo.DestroyObjectImmediate(holder);
                else UdonSharpUndo.DestroyImmediate(extra);
            }
            Activate(kept.transform);
        }

        // Replaces every reference to one object in the scripts of the scene, except AsoConfig.
        public static void Repoint(Scene scene, Object from, Object to)
        {
            if (from == null || from == to) return;
            foreach (MonoBehaviour behaviour in AsoSceneProcessor.InScene<MonoBehaviour>(scene).Where(behaviour => behaviour != null && !(behaviour is AsoConfig)))
            {
                SerializedObject data = new SerializedObject(behaviour);
                SerializedProperty property = data.GetIterator();
                bool changed = false;
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue != from) continue;
                    property.objectReferenceValue = to;
                    changed = true;
                }
                if (changed) data.ApplyModifiedProperties();
            }
        }

        public static void UseMipmaps(AsoConfig config)
        {
            if (config.outputMipmaps != AsoMipmaps.On) Change(config, () => config.outputMipmaps = AsoMipmaps.On);
            AsoPlayerTextures.Apply(config);
        }
    }
}
