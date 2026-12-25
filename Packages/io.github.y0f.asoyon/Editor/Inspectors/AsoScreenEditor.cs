// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    [CustomEditor(typeof(AsoScreen))]
    [CanEditMultipleObjects]
    public class AsoScreenEditor : UnityEditor.Editor
    {
        public const string OverlayPart = AsoAssets.Pkg + "/Runtime/Prefabs/Parts/Subtitle Overlay.prefab";

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            AsoScreen screen = (AsoScreen)target;
            AsoGui.Title("Screen", "Shows the video on this object.");
            Link(serializedObject, screen, screen.config);

            AsoGui.Section("Picture");
            AsoGui.Field(serializedObject, "mode", "Mode", "Direct draws the video itself and is the sharpest. Output Texture puts the shared video texture into any material");
            AsoGui.Help(screen.mode == AsoScreenMode.Direct
                ? "Direct: full sharpness, with 3D and 360 video. Uses the asoyon Screen material."
                : "Output Texture: works with every shader. The picture has the size of the shared texture.");
            AsoGui.Field(serializedObject, "kind", "Shape", "Flat for a normal screen, Sphere for a dome that shows 360 video around the viewer");
            if (screen.mode == AsoScreenMode.Direct) AsoGui.Field(serializedObject, "fit", "Fit", "Default uses the setting of the player. Contain shows bars, Cover cuts the edges, Stretch distorts");
            if (screen.kind == AsoScreenKind.Flat)
            {
                AsoGui.Field(serializedObject, "aspect", "Width divided by height", "0 measures the object. Set it only when the picture looks squeezed, such as on a curved screen");
                if (screen.aspect <= 0f) AsoGui.Help("Measured: " + AsoScreenShape.Aspect(screen).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " to 1.");
            }
            AsoGui.Field(serializedObject, "showSubtitles", "Subtitles", "Show subtitles on this screen");
            AsoGui.Field(serializedObject, "readableInMirrors", "Readable in mirrors", "Turns the picture and the subtitles around in a mirror, so text can be read. In Output Texture mode, and on a sphere, only the subtitles");
            AsoGui.Field(serializedObject, "realtimeGI", "Light the room", "Realtime GI: the screen lights surfaces around it. The scene needs realtime global illumination, and it costs performance");

            Renderer renderer = screen.GetComponent<Renderer>();
            if (renderer == null) AsoGui.Note("This object has no Mesh Renderer, so there is nothing to show the video on.", MessageType.Error);
            else Material(screen, renderer);

            if (AsoGui.Foldout("Asoyon.ScreenAdvanced", "Advanced"))
            {
                AsoGui.Field(serializedObject, "materialIndex", "Material slot", "Which material of the renderer shows the video. 0 is the first");
                AsoGui.Field(serializedObject, "textureProperty", "Texture name", "The property of the shader that takes the picture, usually _MainTex");
            }
            if (serializedObject.ApplyModifiedProperties())
            {
                foreach (AsoScreen changed in targets) Dress(changed);
            }

            EditorGUILayout.Space(6);
            if (screen.showSubtitles && !serializedObject.isEditingMultipleObjects) Overlay(screen);
            if (AsoIntegrationSetup.LightVolumes.HasLights && GUILayout.Button(new GUIContent("Create area light for this screen", "Adds a light of VRC Light Volumes that has the colours of the video")))
            {
                foreach (AsoScreen lit in targets) AsoIntegrationSetup.LightVolumes.CreateAreaLight(lit);
            }
            AsoGui.Credit();
        }

        public static void Link(SerializedObject data, Component item, AsoConfig reference)
        {
            AsoConfig owner = AsoConfigEditor.Owner(item, reference);
            AsoGui.Field(data, "config", "Player", "Empty means the player this object lies under, or the only one in the scene");
            if (owner == null) AsoGui.Note("Choose the player this belongs to.", MessageType.Error);
            else if (reference == null) AsoGui.Help("Belongs to " + owner.name + ".");
        }

        private static void Material(AsoScreen screen, Renderer renderer)
        {
            Material[] materials = renderer.sharedMaterials;
            if (screen.materialIndex >= materials.Length)
            {
                AsoGui.Note("The object has " + materials.Length + " material slots; slot " + screen.materialIndex + " does not exist.", MessageType.Error);
                return;
            }
            Material material = materials[screen.materialIndex];
            if (screen.mode == AsoScreenMode.Direct)
            {
                if (material != null && material.HasProperty("_AsoState")) return;
                AsoGui.Note("Direct mode needs an asoyon Screen material.", MessageType.Warning, "Use it", () => Assign(screen, AsoScreenShape.MaterialFor(screen, null)));
            }
            else if (material == null || !material.HasProperty(screen.textureProperty))
            {
                AsoGui.Note(material == null ? "The object needs a material." : "The shader " + material.shader.name + " has no texture " + screen.textureProperty + ".", MessageType.Warning);
            }
        }

        // Keeps the packaged material in step with the settings, so the scene view matches the build.
        public static void Dress(AsoScreen screen)
        {
            Renderer renderer = screen.GetComponent<Renderer>();
            if (renderer == null || screen.mode != AsoScreenMode.Direct || screen.materialIndex < 0 || screen.materialIndex >= renderer.sharedMaterials.Length) return;
            Material current = renderer.sharedMaterials[screen.materialIndex];
            Material wanted = AsoScreenShape.MaterialFor(screen, current);
            if (wanted != current) Assign(screen, wanted);
        }

        public static void Assign(AsoScreen screen, Material material)
        {
            Renderer renderer = screen.GetComponent<Renderer>();
            Undo.RecordObject(renderer, "Change screen material");
            Material[] materials = renderer.sharedMaterials;
            materials[screen.materialIndex] = material;
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        private static void Overlay(AsoScreen screen)
        {
            if (screen.transform.Find(AsoBakeText.OverlayName) != null) return;
            AsoGui.Note("This screen has no text for subtitles yet.", MessageType.Info, "Add it", () => AddOverlay(screen));
        }

        // A dome or an object without a mesh has no place for the text.
        public static bool LacksOverlay(AsoScreen screen)
        {
            return screen.kind == AsoScreenKind.Flat && screen.transform.Find(AsoBakeText.OverlayName) == null && AsoScreenShape.FaceOf(screen).Size.y > 0f;
        }

        public static GameObject AddOverlay(AsoScreen screen)
        {
            GameObject overlay = (GameObject)PrefabUtility.InstantiatePrefab(AsoAssets.Load<GameObject>(OverlayPart), screen.transform);
            overlay.name = AsoBakeText.OverlayName;
            Undo.RegisterCreatedObjectUndo(overlay, "Add subtitles");
            FitOverlay(screen, overlay.transform);
            return overlay;
        }

        // The overlay is made for the packaged 3.2 x 1.8 m screen. Keeps its proportions on any screen size and scale.
        public static void FitOverlay(AsoScreen screen, Transform overlay)
        {
            AsoScreenShape.Face face = AsoScreenShape.FaceOf(screen);
            float grow = face.Size.y > 0f ? Mathf.Min(face.Size.x / 3.2f, face.Size.y / 1.8f) : 1f;
            Vector3 scale = screen.transform.lossyScale;
            Vector3 own = AssetScale(overlay) * grow;
            Vector3 front = face.Front - face.Rotation * Vector3.forward * 0.005f;
            overlay.localPosition = new Vector3(Divide(front.x, scale.x), Divide(front.y, scale.y), Divide(front.z, scale.z));
            overlay.localRotation = face.Rotation;
            overlay.localScale = new Vector3(Across(own.x, face.Rotation * Vector3.right, scale), Across(own.y, face.Rotation * Vector3.up, scale), Across(own.z, face.Rotation * Vector3.forward, scale));
        }

        // Converts a length along a direction to the parent's local scale.
        private static float Across(float length, Vector3 direction, Vector3 scale)
        {
            return Divide(length, Vector3.Scale(direction, scale).magnitude);
        }

        private static Vector3 AssetScale(Transform overlay)
        {
            Transform source = PrefabUtility.GetCorrespondingObjectFromSource(overlay);
            return source != null ? source.localScale : overlay.localScale;
        }

        private static float Divide(float value, float by)
        {
            return Mathf.Abs(by) > 0.0001f ? value / Mathf.Abs(by) : value;
        }
    }
}
