// asoyon by y0f (jonathan)
// The haze over the bay. The colours are those of horizon() in Tools/demo/paint_view.py.
#include "UnityCG.cginc"

float3 Srgb(float r, float g, float b)
{
    return GammaToLinearSpace(float3(r, g, b) / 255);
}

// How near a direction is to the moon, 0 to 1.
float Moonward(float3 dir)
{
    float turn = (atan2(dir.z, -dir.x) * 57.29578 - 14) / 40;
    return exp(-turn * turn);
}

float3 HazeColour(float3 dir)
{
    return lerp(Srgb(92, 66, 144), Srgb(184, 80, 146), Moonward(dir));
}
