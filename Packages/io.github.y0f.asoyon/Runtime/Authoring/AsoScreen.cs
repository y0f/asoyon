// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon
{
    public enum AsoScreenMode
    {
        Direct = AsoK.SCREEN_DIRECT,
        OutputTexture = AsoK.SCREEN_OUTPUT_TEXTURE,
    }

    public enum AsoScreenFit
    {
        Default = AsoK.FIT_DEFAULT,
        Contain = AsoK.FIT_CONTAIN,
        Cover = AsoK.FIT_COVER,
        Stretch = AsoK.FIT_STRETCH,
    }

    public enum AsoScreenKind
    {
        Flat = AsoK.KIND_FLAT,
        Sphere = AsoK.KIND_SPHERE,
    }

    public class AsoScreen : MonoBehaviour, IEditorOnly
    {
        // Empty means the player above this object.
        public AsoConfig config;
        [Min(0)] public int materialIndex;
        public string textureProperty = "_MainTex";
        public AsoScreenMode mode = AsoScreenMode.Direct;
        public AsoScreenFit fit = AsoScreenFit.Default;
        public AsoScreenKind kind = AsoScreenKind.Flat;
        // Width over height; 0 takes it from the mesh bounds.
        [Min(0f)] public float aspect;
        public bool realtimeGI;
        public bool showSubtitles = true;
        public bool readableInMirrors = true;
    }
}
