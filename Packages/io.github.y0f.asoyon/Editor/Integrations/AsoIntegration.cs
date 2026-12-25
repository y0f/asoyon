// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asoyon.Editor
{
    public abstract class AsoIntegration
    {
        public abstract string Name { get; }

        // A type that exists only when the package is installed.
        public abstract string Type { get; }

        public abstract string Purpose { get; }

        public bool Installed => AsoForeign.Find(Type) != null;

        private AsoConfig failedFor;
        private string problem;

        // The error of the last setup, or null.
        public string Problem(AsoConfig config)
        {
            return failedFor == config ? problem : null;
        }

        public void Report(AsoConfig config, string message)
        {
            failedFor = config;
            problem = message;
        }

        // What Setup would change, as sentences for the creator. Empty when the player is connected.
        public abstract List<string> Missing(AsoConfig config);

        // What Setup cannot fix, as sentences for the creator.
        public virtual List<string> Notes(AsoConfig config)
        {
            return new List<string>();
        }

        public abstract void Setup(AsoConfig config);

        // True when something of this package in the scene already belongs to the player.
        public abstract bool Uses(AsoConfig config);

        public virtual void DrawOptions(AsoConfig config)
        {
        }

        // Called when the player's textures are replaced by other assets.
        public virtual void Follow(AsoConfig config, Texture from, Texture to)
        {
        }

        protected static Scene SceneOf(AsoConfig config)
        {
            return config.gameObject.scene;
        }

        protected static T[] Parts<T>(AsoConfig config, System.Func<T, AsoConfig> reference) where T : Component
        {
            return AsoSceneProcessor.InScene<T>(SceneOf(config)).Where(item => AsoConfigEditor.Owner(item, reference(item)) == config).ToArray();
        }

        protected static AsoScreen[] FlatScreens(AsoConfig config)
        {
            return Parts<AsoScreen>(config, screen => screen.config).Where(screen => screen.kind == AsoScreenKind.Flat && screen.GetComponent<Renderer>() != null).ToArray();
        }

        protected static float Area(AsoScreen screen)
        {
            Vector2 size = AsoScreenShape.FaceOf(screen).Size;
            return size.x * size.y;
        }

        // Inactive screens come last.
        protected static AsoScreen Largest(IEnumerable<AsoScreen> screens)
        {
            return screens.OrderBy(screen => screen.gameObject.activeInHierarchy ? 0 : 1).ThenByDescending(Area).FirstOrDefault();
        }

        // Gives the player its own textures first if it shares them: the other player would draw into the same texture.
        protected static CustomRenderTexture OwnOutput(AsoConfig config)
        {
            if (AsoPlayerTextures.Shared(config)) AsoPlayerTextures.MakeOwn(config);
            return AsoPlayerTextures.Output(config);
        }

        // LTCGI and Light Volumes need objects that can be picked up marked as moving.
        protected static bool Moves(AsoScreen screen)
        {
            return screen.GetComponentInParent<Rigidbody>(true) != null || screen.GetComponentInParent<VRC.SDKBase.VRC_Pickup>(true) != null;
        }

        protected static void Record(Object target, string action)
        {
            Undo.RecordObject(target, action);
        }

        protected static void Changed(Object target)
        {
            EditorUtility.SetDirty(target);
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
    }
}
