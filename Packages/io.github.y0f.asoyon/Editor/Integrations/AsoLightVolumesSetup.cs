// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Asoyon.Editor
{
    // The wiring differs between the major versions of VRC Light Volumes.
    public sealed class AsoLightVolumesSetup : AsoIntegration
    {
        public const string Package = "red.sim.lightvolumes";
        public const string LightName = "Screen Light";

        private const string Manager = "VRCLightVolumes.LightVolumeManager";
        private const string Setup2 = "VRCLightVolumes.LightVolumeSetup";
        private const string Light3 = "VRCLightVolumes.PointLightVolumeInstance";
        private const string Light2 = "VRCLightVolumes.PointLightVolume";
        private const string Average = "VRCLightVolumes.LightVolumeTVGI";
        private const string Volume = "VRCLightVolumes.LightVolumeInstance";

        private System.Type versioned;
        private int major;

        private const int PointLight = 0;
        private const int AreaLight = 2;
        private const int Custom = 2;

        public override string Name => "VRC Light Volumes";
        public override string Type => Manager;
        public override string Purpose => "The screen colours the light around it.";

        // Version 3 still has the version 2 types to convert old scenes. A copy outside the package manager has no version number;
        // there the light component tells them apart, because version 3 moved the settings onto it.
        public int Major
        {
            get
            {
                System.Type manager = AsoForeign.Find(Manager);
                if (manager == null) return 0;
                // Cached per type, because asking the package manager is slow. Another version loads another type.
                if (versioned != manager)
                {
                    PackageInfo info = PackageInfo.FindForAssembly(manager.Assembly);
                    major = info != null && info.name == Package && int.TryParse(info.version.Split('.')[0], out int found) ? found : 0;
                    versioned = manager;
                }
                if (major > 0) return major;
                System.Type light = AsoForeign.Find(Light3);
                if (light != null && light.GetField("Cookie") != null) return 3;
                return AsoForeign.Find(Light2) != null ? 2 : 1;
            }
        }

        public bool HasLights => Major >= 2;

        private string LightType => Major >= 3 ? Light3 : Light2;
        private string LightTypeField => Major >= 3 ? "LightType" : "Type";
        private string DynamicField => Major >= 3 ? "IsDynamic" : "Dynamic";
        private string SwitchType => Major >= 3 ? Manager : Setup2;

        public override List<string> Missing(AsoConfig config)
        {
            List<string> open = new List<string>();
            Component[] following = Following(config);
            if (HasLights)
            {
                if (following.Length == 0 && Averages(config).Length == 0 && FlatScreens(config).Length > 0) open.Add("No light follows the screen yet.");
                foreach (Component light in following.Where(light => !Wired(config, light))) open.Add("The light '" + light.name + "' does not keep up with the video.");
                if (following.Length > 0) open.AddRange(Switches(config));
            }
            foreach (Component average in Averages(config).Where(average => !AsoForeign.Is(average, "TargetRenderTexture", AsoPlayerTextures.Output(config))))
            {
                open.Add("'" + average.name + "' (TV GI) does not read the video of this player.");
            }
            return open;
        }

        public override List<string> Notes(AsoConfig config)
        {
            List<string> notes = new List<string>();
            if (!HasLights && Averages(config).Length == 0) notes.Add("Version 1 has no lights that can show a picture. Add a Light Volume TVGI component, or update the package.");
            if (HasLights && FlatScreens(config).Length == 0 && Following(config).Length == 0 && Averages(config).Length == 0) notes.Add("This player has no flat screen to take the light from. Add a screen, or pick one of your own lights below.");
            foreach (Component average in Averages(config).Where(Aimless)) notes.Add("'" + average.name + "' (TV GI) has no lights or volumes to colour.");
            return notes;
        }

        public override void Setup(AsoConfig config)
        {
            if (HasLights)
            {
                if (Following(config).Length == 0 && Averages(config).Length == 0)
                {
                    AsoScreen screen = Largest(FlatScreens(config));
                    if (screen != null) Wire(config, LightFor(screen));
                }
                foreach (Component light in Following(config)) Wire(config, light);
                if (Following(config).Length > 0) TurnOn(config);
            }
            foreach (Component average in Averages(config)) AsoForeign.Set(average, "TargetRenderTexture", OwnOutput(config));
            AsoIntegrationSetup.FitOutput(config);
        }

        public override void DrawOptions(AsoConfig config)
        {
            if (HasLights)
            {
                foreach (Component light in Lights(config))
                {
                    bool on = Follows(config, light);
                    bool wants = EditorGUILayout.ToggleLeft(new GUIContent("'" + light.name + "' shows the video", "The light takes its colours from the screen"), on);
                    if (wants == on) continue;
                    Tick(config, light, wants);
                    GUIUtility.ExitGUI();
                }
                foreach (AsoScreen screen in FlatScreens(config).Where(screen => LightOf(screen) == null))
                {
                    if (!GUILayout.Button("Create area light for '" + screen.name + "'", GUILayout.ExpandWidth(false))) continue;
                    CreateAreaLight(screen);
                    GUIUtility.ExitGUI();
                }
                if (AllLights(config).Any(light => AsoForeign.Is(light, LightTypeField, PointLight))) AsoGui.Help("Point lights shine in all directions and cannot show a flat picture. Use a Spot or Area light.");
            }
            foreach (Component average in Averages(config).Where(Aimless))
            {
                if (!GUILayout.Button("Let '" + average.name + "' colour all volumes of the scene", GUILayout.ExpandWidth(false))) continue;
                ColourEverything(average);
                GUIUtility.ExitGUI();
            }
        }

        // Not part of Setup: a baked volume that follows the video is black when nothing plays.
        public void ColourEverything(Component average)
        {
            Component[] volumes = AsoForeign.InScene(average.gameObject.scene, Volume).ToArray();
            SerializedProperty targets = AsoForeign.Get(average, "TargetLightVolumes");
            targets.arraySize = volumes.Length;
            for (int i = 0; i < volumes.Length; i++) targets.GetArrayElementAtIndex(i).objectReferenceValue = volumes[i];
            targets.serializedObject.ApplyModifiedProperties();
        }

        public void Tick(AsoConfig config, Component light, bool on)
        {
            if (on)
            {
                Wire(config, light);
                TurnOn(config);
            }
            else
            {
                AsoForeign.Set(light, "Cookie", null);
                if (ProjectionField(light) != null) AsoForeign.Set(light, ProjectionField(light), 0);
                Refresh(light);
            }
            AsoIntegrationSetup.FitOutput(config);
        }

        public GameObject CreateAreaLight(AsoScreen screen)
        {
            AsoConfig config = AsoConfigEditor.Owner(screen, screen.config);
            Undo.SetCurrentGroupName("Create area light");
            int group = Undo.GetCurrentGroup();
            Component light = LightFor(screen);
            if (config != null)
            {
                Wire(config, light);
                TurnOn(config);
                AsoIntegrationSetup.FitOutput(config);
            }
            Undo.CollapseUndoOperations(group);
            return light.gameObject;
        }

        private Component LightFor(AsoScreen screen)
        {
            Component present = LightOf(screen);
            return present != null ? present : Light(screen);
        }

        // A child on the picture, facing the viewer. The object's scale is the size of the light.
        private Component Light(AsoScreen screen)
        {
            GameObject made = new GameObject(LightName);
            Undo.RegisterCreatedObjectUndo(made, "Create area light");
            Undo.SetTransformParent(made.transform, screen.transform, "Create area light");
            AsoScreenShape.Face face = AsoScreenShape.FaceOf(screen);
            Vector3 scale = screen.transform.lossyScale;
            Quaternion rotation = face.Rotation * Quaternion.Euler(0f, 180f, 0f);
            Vector3 front = face.Front + rotation * Vector3.forward * 0.01f;
            made.transform.localPosition = new Vector3(Divide(front.x, scale.x), Divide(front.y, scale.y), Divide(front.z, scale.z));
            made.transform.localRotation = rotation;
            made.transform.localScale = new Vector3(
                Divide(face.Size.x, Vector3.Scale(rotation * Vector3.right, scale).magnitude),
                Divide(face.Size.y, Vector3.Scale(rotation * Vector3.up, scale).magnitude),
                Divide(1f, Vector3.Scale(rotation * Vector3.forward, scale).magnitude));

            Component light = AsoForeign.Add(made, LightType);
            AsoForeign.Set(light, LightTypeField, AreaLight);
            AsoForeign.Set(light, "Intensity", 1f);
            AsoForeign.Set(light, "Color", Color.white);
            AsoForeign.Set(light, DynamicField, Moves(screen));
            return light;
        }

        private static float Divide(float value, float by)
        {
            return Mathf.Abs(by) > 0.0001f ? value / Mathf.Abs(by) : value;
        }

        // Version 3 derives CustomTexture and ProjectionMode from Cookie and Projection and rebuilds its textures when they differ,
        // so only Cookie and Projection are set.
        private void Wire(AsoConfig config, Component light)
        {
            AsoForeign.Set(light, "Cookie", OwnOutput(config));
            if (ProjectionField(light) != null) AsoForeign.Set(light, ProjectionField(light), Custom);
            if (Major >= 3) AsoForeign.Set(light, "AutoUpdateCustomTexture", true);
            if (Dark(light)) AsoForeign.Set(light, "Color", Color.white);
            Refresh(light);
        }

        private bool Wired(AsoConfig config, Component light)
        {
            return AsoForeign.Is(light, "Cookie", AsoPlayerTextures.Output(config)) && (ProjectionField(light) == null || AsoForeign.Is(light, ProjectionField(light), Custom))
                && (Major < 3 || AsoForeign.Is(light, "AutoUpdateCustomTexture", true)) && !Dark(light);
        }

        private static bool Dark(Component light)
        {
            return AsoForeign.Get(light, "Color").colorValue.maxColorComponent <= 0f;
        }

        // Early 2.x versions call it Shape.
        private static string ProjectionField(Component light)
        {
            return AsoForeign.Has(light, "Projection") ? "Projection" : AsoForeign.Has(light, "Shape") ? "Shape" : null;
        }

        // Version 2 copies light settings to its Udon behaviour only on request; version 3 detects changes.
        private void Refresh(Component light)
        {
            if (Major < 3) AsoForeign.Call(light, "SyncUdonScript");
        }

        // The missing manager settings, as sentences for the creator.
        private IEnumerable<string> Switches(AsoConfig config)
        {
            Component manager = AsoForeign.InScene(SceneOf(config), SwitchType).FirstOrDefault();
            if (manager == null)
            {
                yield return "This scene has no Light Volume Manager yet.";
                yield break;
            }
            if (!AsoForeign.Is(manager, "AutoUpdateTextures", true)) yield return "Light Volumes does not refresh moving pictures (Auto Update Textures is off).";
            if (Carried(config) && !AsoForeign.Is(manager, "AutoUpdateVolumes", true)) yield return "Light Volumes does not move the light of a screen that is carried around (Auto Update Volumes is off).";
        }

        private void TurnOn(AsoConfig config)
        {
            Component manager = AsoForeign.InScene(SceneOf(config), SwitchType).FirstOrDefault();
            if (manager == null)
            {
                GameObject made = new GameObject("Light Volume Manager");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(made, SceneOf(config));
                Undo.RegisterCreatedObjectUndo(made, "Create Light Volume Manager");
                manager = AsoForeign.Add(made, SwitchType);
            }
            AsoForeign.Set(manager, "AutoUpdateTextures", true);
            // Moving lights also need their positions refreshed.
            if (Carried(config)) AsoForeign.Set(manager, "AutoUpdateVolumes", true);
            Refresh(manager);
        }

        private bool Carried(AsoConfig config)
        {
            return Following(config).Any(light => AsoForeign.Is(light, DynamicField, true));
        }

        public override void Follow(AsoConfig config, Texture from, Texture to)
        {
            foreach (string type in new[] { Light3, Light2, Average })
            {
                foreach (Component item in AsoForeign.InScene(SceneOf(config), type))
                {
                    AsoForeign.Repoint(item, from, to);
                    Refresh(item);
                }
            }
        }

        private bool Follows(AsoConfig config, Component light)
        {
            return AsoForeign.Is(light, "Cookie", AsoPlayerTextures.Output(config));
        }

        public Component[] Following(AsoConfig config)
        {
            return HasLights ? Lights(config).Where(light => Follows(config, light)).ToArray() : new Component[0];
        }

        public override bool Uses(AsoConfig config)
        {
            return Following(config).Length > 0 || Averages(config).Any(average => AsoForeign.Is(average, "TargetRenderTexture", AsoPlayerTextures.Output(config)));
        }

        // Lights that show the video but would keep its first frame.
        public Component[] Frozen(AsoConfig config)
        {
            Component[] following = Following(config);
            if (following.Length == 0) return following;
            Component manager = AsoForeign.InScene(SceneOf(config), SwitchType).FirstOrDefault();
            bool off = manager == null || !AsoForeign.Is(manager, "AutoUpdateTextures", true);
            return following.Where(light => off || (Major >= 3 && !AsoForeign.Is(light, "AutoUpdateCustomTexture", true))).ToArray();
        }

        private Component[] AllLights(AsoConfig config)
        {
            return AsoForeign.InScene(SceneOf(config), LightType).ToArray();
        }

        private Component[] Lights(AsoConfig config)
        {
            return AllLights(config).Where(light => !AsoForeign.Is(light, LightTypeField, PointLight)).ToArray();
        }

        private Component LightOf(AsoScreen screen)
        {
            System.Type type = AsoForeign.Find(LightType);
            return screen.GetComponentsInChildren(type, true).FirstOrDefault(light => light.transform.parent == screen.transform && AsoForeign.Is(light, LightTypeField, AreaLight));
        }

        // A TV GI that reads another player's texture belongs to that player.
        private static Component[] Averages(AsoConfig config)
        {
            return AsoForeign.InScene(SceneOf(config), Average).Where(average =>
            {
                AsoConfig owner = AsoIntegrationSetup.OwnerOf(config, AsoForeign.Get(average, "TargetRenderTexture").objectReferenceValue);
                return owner == null || owner == config;
            }).ToArray();
        }

        private static bool Aimless(Component average)
        {
            return !new[] { "TargetLightVolumes", "TargetPointLightVolumes" }.Any(field => AsoForeign.Has(average, field) && AsoForeign.Get(average, field).arraySize > 0);
        }
    }
}
