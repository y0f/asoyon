// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using UnityEngine;

namespace Asoyon.Editor
{
    // Two players that draw into one render texture show the same video. ASO0006 reports it at build time;
    // here the later player gets copies that exist only in the processed scene.
    public sealed class AsoTextureClaims
    {
        private readonly HashSet<Object> taken = new HashSet<Object>();

        public CustomRenderTexture Claim(CustomRenderTexture texture)
        {
            if (texture == null) return null;
            bool free = taken.Add(texture);
            if (texture.material != null) free &= taken.Add(texture.material);
            if (free) return texture;

            CustomRenderTexture copy = Object.Instantiate(texture);
            copy.name = texture.name;
            if (texture.material != null) copy.material = new Material(texture.material);
            return copy;
        }
    }
}
