// asoyon by y0f (jonathan)
// The light switch of the demo room: 0 is lit, 1 is dark. The Udon behaviour on the lamp sets it for the whole scene.
#ifndef ASOYON_DEMO_DARK
#define ASOYON_DEMO_DARK

float _Udon_AsoDemoDark;

// The one colour of everything that glows in the dark.
static const float3 Phosphor = float3(0.20, 0.80, 0.52);

// What of a picture glows. Compression moves its alpha a little, which must not light up a wall.
float Glows(float alpha)
{
    return saturate(1.05 - 1.1 * alpha);
}

// A dark gradient has fewer steps than the eye can see. A little noise, smaller than one step, hides them.
float3 Dithered(float3 color, float2 pixel)
{
    float noise = frac(52.9829189 * frac(dot(floor(pixel), float2(0.06711056, 0.00583715)))) - 0.5;
    color = sqrt(max(color, 0)) + noise / 255;
    return color * abs(color);
}
#endif
