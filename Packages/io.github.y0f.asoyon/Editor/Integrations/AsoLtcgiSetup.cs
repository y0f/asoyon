// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    // LTCGI reads the output texture, which stays the same object, so nothing has to run in the world.
    public sealed class AsoLtcgiSetup : AsoIntegration
    {
        public const string LinkName = "asoyon LTCGI Link";
        public const string Screen = "pi.LTCGI.LTCGI_Screen";

        // Values of pi.LTCGI.ColorMode.
        private const int Static = 0;
        private const int Texture = 1;

        public override string Name => "LTCGI";
        public override string Type => "pi.LTCGI.LTCGI_Controller";
        public override string Purpose => "The screen lights the room and shows in reflections.";

        public Component InSceneOf(AsoConfig config)
        {
            return AsoForeign.InScene(SceneOf(config), Type).FirstOrDefault();
        }

        public override List<string> Missing(AsoConfig config)
        {
            List<string> open = new List<string>();
            Component controller = InSceneOf(config);
            if (controller == null)
            {
                open.Add("This scene has no LTCGI Controller yet.");
                return open;
            }
            if (!AsoForeign.Is(controller, "VideoTexture", AsoPlayerTextures.Output(config)))
            {
                AsoConfig other = AsoIntegrationSetup.OwnerOf(config, AsoForeign.Get(controller, "VideoTexture").objectReferenceValue);
                open.Add(other != null ? "LTCGI shows the video of '" + other.name + "'." : "LTCGI does not show the video of this player.");
            }
            AsoScreen[] lit = Lit(config);
            if (lit.Length == 0 && Usable(config).Length > 0) open.Add("No screen of this player gives light yet.");
            foreach (AsoScreen screen in lit.Where(screen => !Dressed(screen))) open.Add("The screen '" + screen.name + "' shines white, not in the colours of the video.");
            if (Blurry(controller, config)) open.Add("The video texture has no mipmaps, so reflections flicker.");
            return open;
        }

        public override List<string> Notes(AsoConfig config)
        {
            List<string> notes = new List<string>();
            foreach (AsoScreen screen in FlatScreens(config).Where(screen => !Fits(screen)))
            {
                notes.Add("The screen '" + screen.name + "' is not a flat rectangle of four corners. LTCGI cannot use it.");
            }
            Component controller = InSceneOf(config);
            GameObject other = controller != null ? OtherAdapter(controller) : null;
            if (other != null) notes.Add("LTCGI is also connected to '" + other.name + "', which can take the picture over while the world runs. To remove it, select the LTCGI Controller and press Un-Configure.");
            if (AsoForeign.InScene(SceneOf(config), Screen).Count(screen => screen.gameObject.activeInHierarchy) > 1) notes.Add("On Quest and phones LTCGI works with one screen. Switch the others off for those builds.");
            return notes;
        }

        public override void Setup(AsoConfig config)
        {
            Component controller = InSceneOf(config);
            if (controller == null) controller = AsoForeign.AddPrefab(SceneOf(config), "LTCGI Controller", Type);
            Setup(config, controller);
        }

        public override bool Uses(AsoConfig config)
        {
            Component controller = InSceneOf(config);
            return controller != null && AsoForeign.Is(controller, "VideoTexture", AsoPlayerTextures.Output(config));
        }

        // Returns the object that LTCGI's Un-Configure button may destroy.
        public GameObject Setup(AsoConfig config, Component controller)
        {
            AsoForeign.Set(controller, "VideoTexture", OwnOutput(config));
            AsoScreen[] lit = Lit(config);
            // Only one, because LTCGI supports one screen on Quest. The window offers the others.
            if (lit.Length == 0 && Usable(config).Length > 0) lit = new[] { Largest(Usable(config)) };
            foreach (AsoScreen screen in lit) Dress(screen);
            if (config.outputMipmaps == AsoMipmaps.Off && Blurry(controller, config))
            {
                Record(config, "Set up LTCGI");
                config.outputMipmaps = AsoMipmaps.Auto;
                Changed(config);
            }
            AsoIntegrationSetup.FitOutput(config);
            // An adapter of another player stays configured: Un-Configure in LTCGI is how the creator removes it.
            GameObject link = OtherAdapter(controller) == null ? Link(config) : null;
            if (link != null) AsoForeign.Set(controller, "ConfiguredAdapter", link);
            AsoForeign.Call(controller, "UpdateMaterials");
            return link;
        }

        private static GameObject OtherAdapter(Component controller)
        {
            GameObject adapter = (GameObject)AsoForeign.Get(controller, "ConfiguredAdapter").objectReferenceValue;
            return adapter != null && adapter.GetComponent<AsoLtcgiLink>() == null ? adapter : null;
        }

        public override void DrawOptions(AsoConfig config)
        {
            foreach (AsoScreen screen in Usable(config))
            {
                bool on = Emitter(screen) != null;
                bool wants = EditorGUILayout.ToggleLeft(new GUIContent("Light from '" + screen.name + "'", "Adds the LTCGI Screen component to it"), on);
                if (wants == on) continue;
                Light(config, screen, wants);
                GUIUtility.ExitGUI();
            }
            AsoGui.Help("Only floors and walls with a shader that supports LTCGI show the light.");
        }

        public void Light(AsoConfig config, AsoScreen screen, bool on)
        {
            if (on) Dress(screen);
            else if (Emitter(screen) != null) Undo.DestroyObjectImmediate(Emitter(screen));
            AsoIntegrationSetup.FitOutput(config);
            Component controller = InSceneOf(config);
            if (controller != null) AsoForeign.Call(controller, "UpdateMaterials");
        }

        public override void Follow(AsoConfig config, Texture from, Texture to)
        {
            foreach (Component controller in AsoForeign.InScene(SceneOf(config), Type))
            {
                if (!AsoForeign.Is(controller, "VideoTexture", from)) continue;
                AsoForeign.Set(controller, "VideoTexture", to);
                AsoForeign.Call(controller, "UpdateMaterials");
            }
        }

        private static void Dress(AsoScreen screen)
        {
            Component emitter = Emitter(screen);
            if (emitter == null) emitter = AsoForeign.Add(screen.gameObject, Screen);
            // A new emitter is Static, which is plain white. Any other mode is the creator's choice.
            if (AsoForeign.Is(emitter, "ColorMode", Static)) AsoForeign.Set(emitter, "ColorMode", Texture);
            // Texture 0 is the video; the others are baked by LTCGI.
            if (AsoForeign.Is(emitter, "ColorMode", Texture)) AsoForeign.Set(emitter, "TextureIndex", 0);
            if (Moves(screen)) AsoForeign.Set(emitter, "Dynamic", true);
        }

        private static bool Dressed(AsoScreen screen)
        {
            Component emitter = Emitter(screen);
            return !AsoForeign.Is(emitter, "ColorMode", Static) && (!AsoForeign.Is(emitter, "ColorMode", Texture) || AsoForeign.Is(emitter, "TextureIndex", 0))
                && (!Moves(screen) || AsoForeign.Is(emitter, "Dynamic", true));
        }

        public static Component Emitter(AsoScreen screen)
        {
            return AsoForeign.On(screen, Screen);
        }

        private static AsoScreen[] Lit(AsoConfig config)
        {
            return Usable(config).Where(screen => Emitter(screen) != null).ToArray();
        }

        private static AsoScreen[] Usable(AsoConfig config)
        {
            return FlatScreens(config).Where(Fits).ToArray();
        }

        // LTCGI supports a curved screen only when its Cylinder option is on.
        private static bool Fits(AsoScreen screen)
        {
            Component emitter = Emitter(screen);
            return IsQuad(screen) || (emitter != null && AsoForeign.Has(emitter, "Cylinder") && AsoForeign.Is(emitter, "Cylinder", true));
        }

        private static bool IsQuad(AsoScreen screen)
        {
            MeshFilter filter = screen.GetComponent<MeshFilter>();
            return filter != null && filter.sharedMesh != null && filter.sharedMesh.vertexCount == 4;
        }

        // Fast Sampling reads the mip levels of the video texture. Outside PC builds it is always on and the field does not exist.
        private static bool Blurry(Component controller, AsoConfig config)
        {
            if (AsoPlayerTextures.Output(config).useMipMap || !AsoForeign.Is(controller, "VideoTexture", AsoPlayerTextures.Output(config))) return false;
            return config.outputMipmaps == AsoMipmaps.Auto || NeedsMipmaps(controller, AsoSceneProcessor.MobileTarget);
        }

        public static bool NeedsMipmaps(Component controller, bool mobile)
        {
            return mobile || !AsoForeign.Has(controller, "FastSampling") || AsoForeign.Is(controller, "FastSampling", true);
        }

        private static GameObject Link(AsoConfig config)
        {
            AsoLtcgiLink link = config.GetComponentInChildren<AsoLtcgiLink>(true);
            if (link != null) return link.gameObject;
            GameObject made = new GameObject(LinkName) { hideFlags = HideFlags.HideInHierarchy, tag = "EditorOnly" };
            Undo.RegisterCreatedObjectUndo(made, "Set up LTCGI");
            Undo.SetTransformParent(made.transform, config.transform, "Set up LTCGI");
            Undo.AddComponent<AsoLtcgiLink>(made);
            return made;
        }
    }
}
