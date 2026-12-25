// asoyon by y0f (jonathan)
// The haze colours match horizon() in Tools/demo/paint_view.py.
#include "UnityCG.cginc"

float3 Srgb(float r, float g, float b)
{
    return GammaToLinearSpace(float3(r, g, b) / 255);
}

// 1 towards the moon, 0 away from it.
float Moonward(float3 dir)
{
    float turn = (atan2(dir.z, -dir.x) * 57.29578 - 14) / 40;
    return exp(-turn * turn);
}

float3 HazeColour(float3 dir)
{
    return lerp(Srgb(53, 49, 106), Srgb(140, 58, 120), Moonward(dir));
}
