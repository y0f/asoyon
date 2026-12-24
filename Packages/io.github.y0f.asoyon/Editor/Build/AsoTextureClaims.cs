// asoyon by y0f (jonathan)
using System.Collections.Generic;
using UnityEngine;

namespace Asoyon.Editor
{
    // Two players that draw into one render texture show each other's video. ASO0006 reports it at build time; until it is fixed,
    // the later player gets copies that live in the processed scene only.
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
