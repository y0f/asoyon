// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// The shaders of the demo room (Packages/io.github.y0f.asoyon/Samples/Demo/Shaders) in GLSL ES 3.0, line by line where the
// language allows it, and two that only the walk has: the trip on the screen and the outline of what can be used. The room is
// left-handed as in Unity, and every colour is linear until present() shows it. bundle_walk.py packs the texts marked glsl.

const head = /* glsl */`#version 300 es
precision highp float;
precision highp int;
precision highp sampler2D;
precision highp samplerCube;
uniform mat4 uViewProj;
uniform vec3 uEye;
// Seconds, and the two numbers of the light switch: both 0 is black light.
uniform float uTime, uLit, uPlain;
#define saturate(x) clamp(x, 0.0, 1.0)
#define DARK (1.0 - uLit)
#define TRIP (1.0 - uPlain)

const vec3 Phosphor = vec3(0.80, 0.24, 0.50);
const vec3 NeonPink = vec3(1.0, 0.16, 0.45);
const vec3 NeonSpot = vec3(4.0, 1.84, 0.7);

// smoothstep as HLSL has it: GLSL leaves it undefined from a greater edge down to a smaller one.
float ramp(float a, float b, float x) { float t = saturate((x - a) / (b - a)); return t * t * (3.0 - 2.0 * t); }
vec2 ramp(float a, float b, vec2 x) { vec2 t = saturate((x - a) / (b - a)); return t * t * (3.0 - 2.0 * t); }

vec3 Linear(vec3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
vec3 Srgb(float r, float g, float b) { return Linear(vec3(r, g, b) / 255.0); }
float Glows(float alpha) { return saturate(1.05 - 1.1 * alpha); }

vec3 Dithered(vec3 color, vec2 pixel) {
  float grain = fract(52.9829189 * fract(dot(floor(pixel), vec2(0.06711056, 0.00583715)))) - 0.5;
  color = sqrt(max(color, 0.0)) + grain / 255.0;
  return color * abs(color);
}

vec3 RoomHit(vec3 world, vec3 mirror) {
  vec3 wall = (vec3(mirror.x > 0.0 ? 4.2 : -4.2, mirror.y > 0.0 ? 3.7 : 0.0, mirror.z > 0.0 ? 3.6 : -3.6) - world) / mirror;
  return world + mirror * max(min(wall.x, min(wall.y, wall.z)), 0.0) - vec3(0.0, 1.5, 0.0);
}

vec3 Palette(float t) {
  vec3 share = 0.5 + 0.5 * cos(6.2832 * (t + vec3(0.0, 0.3333, 0.6667)));
  share *= share * share;
  return (vec3(1.0, 0.10, 0.52) * share.x + vec3(0.05, 0.78, 0.95) * share.y + vec3(0.42, 0.16, 1.0) * share.z) / (share.x + share.y + share.z);
}

float Drift(vec3 world) { return world.x * 0.07 + world.z * 0.03 - uTime * 0.022; }
vec3 NeonColour(float along) { return mix(NeonPink, Palette(along * 0.25 + 0.05 - uTime * 0.022) * 1.15, 0.8 * TRIP); }

float Moonward(vec3 dir) {
  float turn = (atan(dir.z, -dir.x) * 57.29578 - 14.0) / 40.0;
  return exp(-turn * turn);
}
vec3 HazeColour(vec3 dir) { return mix(Srgb(42.0, 42.0, 76.0), Srgb(94.0, 54.0, 88.0), Moonward(dir)); }
`;

// The baked reflection has plain mip levels here, where Unity blurs each level as a rough mirror would. Four levels more
// at its full size come closest to that, measured against pictures from Unity, and one less at each halving.
const mirrored = /* glsl */`
uniform samplerCube uRoom, uRoomDark;
vec3 Blurred(samplerCube room, vec3 hit, float blur) {
  return textureLod(room, hit, blur + log2(float(textureSize(room, 0).x)) - 5.0).rgb;
}
vec3 Reflection(vec3 hit, float blur) {
  vec3 seen = vec3(0.0);
  if (DARK < 1.0) seen = Blurred(uRoom, hit, blur) * (1.0 - DARK);
  if (DARK > 0.0) seen += Blurred(uRoomDark, hit, blur) * DARK;
  return seen;
}
`;

const roomVertex = /* glsl */`
layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec4 aColor;
layout(location = 3) in vec2 aUv0;
layout(location = 4) in vec2 aUv1;
layout(location = 5) in vec2 aUv2;
layout(location = 6) in vec3 aUv3;
uniform sampler2D uScreen;
uniform float uScreenLight;
out vec4 vColor;
out vec4 vUv;
out vec3 vWorld, vNormal, vLight;
flat out vec3 vVideo;
out vec2 vKind;
void main() {
  gl_Position = uViewProj * vec4(aPosition, 1.0);
  vWorld = aPosition;
  vNormal = aNormal;
  vColor = vec4(Linear(aColor.rgb), aColor.a);
  vUv = vec4(aUv0, aUv1);
  vLight = aUv3;
  vKind = aUv2;
  vVideo = textureLod(uScreen, vec2(0.5), 10.0).rgb * uScreenLight;
}
`;

const roomFragment = mirrored + /* glsl */`
uniform sampler2D uAtlas, uScreen, uLight;
uniform vec3 uScreenCenter, uScreenRight, uScreenUp;
uniform float uScreenMirror, uLightRange;
in vec4 vColor;
in vec4 vUv;
in vec3 vWorld, vNormal, vLight;
flat in vec3 vVideo;
in vec2 vKind;
out vec4 oColor;

float Sofa(vec3 world, vec3 mirror) {
  vec3 a = (vec3(-1.71, 0.08, -1.5) - world) / mirror, b = (vec3(1.71, 0.74, -0.42) - world) / mirror;
  vec3 enter = min(a, b), leave = max(a, b);
  return saturate((min(leave.x, min(leave.y, leave.z)) - max(max(enter.x, max(enter.y, enter.z)), 0.0)) * 4.0);
}

vec3 Night(vec3 world, vec3 n) {
  vec3 to = NeonSpot - world;
  float away = dot(to, to);
  float below = 0.99 - world.y;
  float open = below > 0.0 ? max(ramp(0.45 * below, 1.4 * below + 0.02, 3.52 - world.x), ramp(1.3, 1.7, abs(world.z - 0.7))) : 1.0;
  float wide = (0.07 * DARK + 0.45 * TRIP) / (1.0 + away * 0.9), close = 0.8 * DARK * (1.0 - 0.6 * TRIP) / (1.0 + away * 3.5);
  vec3 light = NeonColour(0.0) * (wide + close) * saturate(dot(n, to) * inversesqrt(away) * 0.85 + 0.15) * open;
  if (TRIP > 0.0) {
    to = vec3(clamp(world.x, -1.4, 1.4), 0.02, clamp(world.z, -0.5, 1.5)) - world;
    away = dot(to, to) + 0.0001;
    vec3 rug = Palette(Drift(vec3(0.0, 0.0, 0.5)) + 0.08) * saturate(dot(n, to) * inversesqrt(away)) * saturate(-to.y * inversesqrt(away)) / (1.0 + away * 0.5);
    light += (rug * 0.22 + vec3(0.012, 0.005, 0.034)) * TRIP;
  }
  return light;
}

vec3 Fluorescent(vec2 kind, vec3 world, vec3 n, vec3 paint, float woven, float fresnel) {
  float t = uTime, drift = Drift(world);
  vec3 glow;
  if (kind.x < 1.5) glow = paint * vec3(1.25, 1.2, 1.7);
  else if (kind.x < 2.5) glow = Palette(drift) * 0.85;
  else if (kind.x < 3.5) {
    vec2 p = world.xz - vec2(0.0, 0.5);
    float r = length(p);
    float petal = cos(abs(fract(atan(p.y, p.x) * 1.27324) - 0.5) * 6.2832);
    float rings = ramp(0.35, 0.95, 0.5 + 0.5 * sin(r * 19.0 - t * 0.3 + 1.6 * petal * (0.6 + 0.4 * sin(r * 3.0 - t * 0.13))));
    float beat = ramp(0.4, 1.0, 0.5 + 0.5 * sin(r * 22.0 + t * 0.21 - 2.6 * petal));
    glow = Palette(drift + r * 0.16 + 0.1 * petal) * (0.05 + rings * (0.3 + 0.7 * beat)) + Palette(drift + 0.36 + r * 0.16) * beat * (1.0 - rings) * 0.3;
    glow *= 0.36 + 0.3 * woven;
  } else if (kind.x < 4.5) {
    vec2 p = world.xz * 0.8;
    p += 0.55 * sin(p.yx * 1.9 + t * vec2(0.08, 0.06));
#ifndef MOBILE
    p += 0.3 * sin(p.yx * 3.1 - t * vec2(0.05, 0.09) + 1.3);
#endif
    float film = sin(p.x * 2.3 + p.y * 1.1) * sin(p.y * 2.6 - p.x * 0.6);
    glow = Palette(drift + film * 0.22) * (0.03 + 0.26 * ramp(-0.15, 0.55, film)) + Palette(drift + 0.3 + film * 0.3) * exp(-abs(film - 0.2) * 7.0) * 0.3;
    glow *= saturate((1.9 - world.z) * 0.7);
  } else glow = Palette(drift + 0.33 + fresnel * 0.5 + n.y * 0.2) * (0.2 + 0.8 * fresnel);
  return glow * kind.y * (0.85 + 0.15 * sin(t * 0.35 + world.x * 0.4));
}

void main() {
  vec3 n = normalize(vNormal);
  vec3 view = normalize(vWorld - uEye);
  vec3 atlas = texture(uAtlas, vUv.xy).rgb;
  vec3 paint = atlas * vColor.rgb;

#ifdef LIGHTMAP
  vec3 light = texture(uLight, vUv.zw).rgb;
  light *= light * uLightRange;
#else
  vec3 light = vLight;
#endif
  float window = ramp(0.1, 0.9, light.b * 1.5 / (light.r + 0.09) - 0.2) * saturate(0.62 - vWorld.x / 9.0);
  light = mix(light, light * window * vec3(0.34, 0.33, 0.52), DARK);
  float strong = dot(light, vec3(0.35, 0.45, 0.2));
  light = light * ramp(-0.25, 0.28, strong) + mix(vec3(0.026, 0.023, 0.050), vec3(0.008, 0.028, 0.054), saturate(vWorld.x * 0.2 + 0.4)) * (1.0 - 0.6 * DARK);
  light = light / (1.0 + 0.30 * max(light.r, max(light.g, light.b)));
  if (DARK > 0.0) light += Night(vWorld, n);

  vec3 front = normalize(cross(uScreenUp, uScreenRight));
  vec3 to = uScreenCenter - vWorld;
  float away = dot(to, to);
  to /= sqrt(away);
  float area = 4.0 * length(uScreenRight) * length(uScreenUp);
  light += vVideo * saturate(dot(n, to) * 0.8 + 0.2) * saturate(-dot(front, to)) * area / (3.14159265 * away + area);

  float grazing = 1.0 - saturate(-dot(view, n));
  float fresnel = grazing * grazing * grazing;
  float polish = vColor.a;
  vec3 mirror = reflect(view, n);

#ifdef FLOOR
  vec2 tile = vWorld.xz / 1.2 + vec2(0.5, 0.0);
  vec2 number = floor(tile);
  float tone = fract(sin(dot(number, vec2(12.9, 78.2))) * 437.5);
  vec2 pixel = max(fwidth(tile), 1e-4);
  vec2 gap = abs(fract(tile + 0.5) - 0.5);
  vec2 groove = saturate((0.0035 - gap) / pixel + 0.5) * saturate(0.007 / pixel);
  float joint = max(groove.x, groove.y);
  vec2 lip = saturate((0.011 - gap) / pixel + 0.5) * saturate(0.015 / pixel);
  float damp = 0.5 + 0.5 * sin(vWorld.x * 1.9 + 1.6 * sin(vWorld.z * 1.3)) * sin(vWorld.z * 2.3 + 1.1 * sin(vWorld.x * 0.8 + 2.0));
  paint *= (0.88 + 0.24 * tone) * (1.01 - 0.03 * damp);
  polish *= (1.0 - 0.75 * joint) * (0.94 + 0.08 * damp);
  mirror.xz += (tone - 0.5) * 0.012;
  vec3 color = paint * light * (1.0 - 0.6 * joint);
  color += light * 0.05 * max(lip.x, lip.y) * (1.0 - joint);
  if (TRIP > 0.0) {
    vec2 seam = saturate((0.0055 - gap) / pixel + 0.5) * saturate(0.011 / pixel);
    float ring = length(vWorld.xz - vec2(0.0, 0.5));
    float wave = 0.5 + 0.5 * sin(ring * 1.5 - uTime * 0.45);
    color += Palette(Drift(vWorld) + ring * 0.1) * max(seam.x, seam.y) * (0.15 + 0.2 * wave * wave) * saturate((2.6 - vWorld.z) * 0.8) * TRIP;
  }
  float open = 1.0 - Sofa(vWorld, mirror);
  float shine = open * polish * (0.34 + 0.66 * fresnel);
  if (shine > 0.0) color += Reflection(RoomHit(vWorld, mirror), 1.6 + tone * 0.3) * shine;

  float toward = -dot(mirror, front);
  float reach = dot(vWorld - uScreenCenter, front) / max(toward, 0.001);
  vec3 hit = vWorld + mirror * reach - uScreenCenter;
  vec2 at = vec2(dot(hit, uScreenRight) / dot(uScreenRight, uScreenRight), dot(hit, uScreenUp) / dot(uScreenUp, uScreenUp));
  float blur = saturate(reach * 0.16) + 0.02;
  vec2 edge = 1.0 - smoothstep(1.0 - blur, 1.0 + blur, abs(at));
  vec2 rug = abs(vWorld.xz - vec2(0.0, 0.5)) - vec2(1.75, 1.25);
  shine *= edge.x * edge.y * step(0.001, toward) * step(0.0, reach) * uScreenMirror / (1.0 + 0.2 * reach) * ramp(0.03, 0.6, max(rug.x, rug.y));
  if (shine > 0.0) {
    float level = 1.2 + 1.5 * reach;
    vec3 film = textureLod(uScreen, at * 0.5 + 0.5, level).rgb;
#ifndef MOBILE
    if (TRIP > 0.0) {
      vec2 apart = vec2(0.05 * sin(uTime * 0.3 + vWorld.x), 0.03) * TRIP;
      film.r = textureLod(uScreen, (at + apart) * 0.5 + 0.5, level).r;
      film.b = textureLod(uScreen, (at - apart) * 0.5 + 0.5, level).b;
    }
#endif
    color += film * shine;
  }
#else
  vec3 color = paint * light;
  if (polish > 0.045) color += Reflection(RoomHit(vWorld, mirror), 4.0 - 3.5 * polish) * polish * (0.10 + 0.9 * fresnel);

  float rim = fresnel * saturate(polish * 40.0) * saturate(strong * 1.6 + 0.12);
  color += rim * (vec3(0.36, 0.15, 0.30) * saturate(0.35 - n.x) + vec3(0.06, 0.22, 0.30) * saturate(n.x - 0.1)) * (0.3 + paint);
  if (TRIP > 0.0 && vKind.x > 0.5) color += Fluorescent(vKind, vWorld, n, paint, atlas.g, fresnel) * TRIP;
#endif
  oColor = vec4(Dithered(color, gl_FragCoord.xy), 1.0);
}
`;

const glowVertex = /* glsl */`
layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec4 aColor;
layout(location = 3) in vec2 aUv0;
layout(location = 6) in vec4 aUv3;
out vec3 vColor, vNormal, vView, vWorld;
out vec2 vUv;
flat out vec4 vKind;
void main() {
  gl_Position = uViewProj * vec4(aPosition, 1.0);
  vColor = Linear(aColor.rgb);
  vUv = aUv0;
  vNormal = aNormal;
  vView = uEye - aPosition;
  vKind = aUv3;
  vWorld = aPosition;
}
`;

const glowFragment = /* glsl */`
uniform sampler2D uAtlas;
in vec3 vColor, vNormal, vView, vWorld;
in vec2 vUv;
flat in vec4 vKind;
out vec4 oColor;

#ifdef MOBILE
const int Lumps = 4;
#else
const int Lumps = 6;
#endif

vec3 Lava(vec3 at, vec3 view, float facing, float window) {
  const float Tall = 0.3;
  float t = uTime, thick = 0.0, height = 0.0;
  for (int k = 0; k < Lumps; k++) {
    float f = float(k), seed = f * 1.7 + 0.4;
    float rise = k == 0 ? 0.04 + 0.03 * sin(t * 0.19) : k == 1 ? 0.93 + 0.04 * sin(t * 0.13 + 2.0) : 0.5 + 0.44 * sin(t * (0.09 + 0.025 * f) + seed * 2.3);
    float size = k == 0 ? 0.05 : 0.021 + 0.006 * sin(seed * 5.0 + t * 0.21);
    vec3 middle = vec3(0.014 * sin(t * 0.11 + seed * 3.0), rise * Tall, 0.014 * cos(t * 0.09 + seed * 4.0)) * vec3(1.0 - 0.6 * rise, 1.0, 1.0 - 0.6 * rise);
    size *= 1.0 - 0.35 * rise;
    vec3 to = middle - at;
    float along = max(dot(to, view), 0.0);
    float near = dot(to, to) - along * along;
    float share = size * size / (near + size * size * 0.12);
    thick += share;
    height += share * rise;
  }
  float up = saturate(at.y / Tall), wax = ramp(0.92, 1.12, thick);
  height = saturate(height / max(thick, 0.001));
  float trip = TRIP;
  vec3 warm = mix(vec3(1.0, 0.20, 0.42), Palette(Drift(vec3(0.0)) + 0.1 + height * 0.3), 0.85 * trip);
  vec3 water = mix(vec3(0.42, 0.05, 0.36), Palette(Drift(vec3(0.0)) + 0.6) * vec3(0.4, 0.3, 0.45), 0.85 * trip);
  vec3 color = water * (0.22 + 0.9 * (1.0 - up) * (1.0 - up)) * (0.55 + 0.45 * facing);
  vec3 lump = mix(warm * 0.8, warm * 0.75 + vec3(0.4, 0.3, 0.22), saturate((thick - 1.1) * 0.45)) * (0.45 + 0.85 * (1.0 - height) * (1.0 - height));
  color = mix(color, lump, wax);
  float edge = 1.0 - facing;
  color *= 1.0 - 0.55 * edge * edge;
  color += vec3(0.30, 0.22, 0.42) * edge * edge * edge * edge + vec3(0.5, 0.42, 0.6) * window;
  return color * (1.0 - 0.3 * DARK * (1.0 - trip));
}

void main() {
  float facing = saturate(dot(normalize(vNormal), normalize(vView)));
  vec4 atlas = texture(uAtlas, vUv);
  if (vKind.x > 1.5) {
    vec3 bottom = vec3(vKind.z, vKind.y, vKind.w);
    float window = pow(saturate(dot(normalize(vNormal), vec3(-0.76, 0.32, 0.56))), 40.0);
    oColor = vec4(Lava(vWorld - bottom, -normalize(vView), facing, window), 1.0);
    return;
  }
  vec3 color = vColor * atlas.rgb * (0.82 + 0.3 * facing + 0.18 * facing * facing);
  float neon = vKind.x * vKind.y;
  if (neon > 0.0) color = NeonColour(vWorld.y - vWorld.z) * (0.75 + 0.5 * facing) + facing * facing * facing * 0.5;
  float night = saturate(vKind.x);
  vec3 off = mix(dot(color, vec3(0.33)) * vec3(0.03, 0.022, 0.05), color * vec3(0.30, 0.13, 0.20), night);
  off = mix(off, color * mix(0.62, 1.0, TRIP), saturate(neon));
  color = mix(color, off, DARK) + Phosphor * Glows(atlas.a) * (0.2 + 0.16 * facing) * DARK;
  oColor = vec4(color, 1.0);
}
`;

const haloVertex = /* glsl */`
layout(location = 0) in vec3 aPosition;
layout(location = 2) in vec4 aColor;
layout(location = 3) in vec2 aUv0;
layout(location = 4) in vec4 aUv1;
out vec3 vColor;
out vec2 vUv;
void main() {
  vec3 world = aPosition;
  vec4 kind = aUv1;
  float light = aColor.a;
  vec2 corner = aUv0;
  vec3 tint = Linear(aColor.rgb);
  if (kind.x < 0.5 || kind.x > 1.5) {
    vec3 ahead = normalize(world - uEye);
    vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), ahead));
    float nearer = max(1.0 - kind.y / distance(world, uEye), 0.2);
    world = uEye + (world - uEye) * nearer;
    kind.y *= nearer;
    world += (right * corner.x + cross(ahead, right) * corner.y) * kind.y;
    if (kind.z > 0.0) light *= ramp(-0.2, 0.7, sin(uTime * kind.z + kind.w * 6.28));
  } else {
    float fall = fract(kind.w + uTime * kind.z);
    world.y += 7.0 - 15.0 * fall;
    world.z -= 1.2 * fall;
    vec3 ahead = world - uEye;
    vec3 right = normalize(vec3(ahead.z, 0.0, -ahead.x));
    world += right * corner.x * 0.006 + vec3(0.0, 1.0, -0.08) * corner.y * kind.y;
    light *= ramp(0.0, 0.1, fall) * ramp(1.0, 0.9, fall);
    tint = mix(tint, Palette(kind.w * 3.0 + uTime * 0.02) * 1.6, 0.8 * TRIP);
  }
  if (world.x > -4.25 && kind.x < 1.5) light *= 1.0 - DARK;
  if (kind.x > 2.5) {
    light *= 1.0 - 0.4 * DARK;
    tint = mix(tint, NeonColour(0.0), TRIP);
  }
  gl_Position = light > 0.002 ? uViewProj * vec4(world, 1.0) : vec4(0.0);
  vColor = tint * light * 1.5;
  vUv = corner;
}
`;

const haloFragment = /* glsl */`
in vec3 vColor;
in vec2 vUv;
out vec4 oColor;
void main() {
  float disc = saturate(1.0 - length(vUv));
  oColor = vec4(vColor * disc * disc, 1.0);
}
`;

const cityVertex = /* glsl */`
layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec4 aColor;
layout(location = 3) in vec2 aUv0;
layout(location = 4) in vec4 aUv1;
layout(location = 5) in vec4 aUv2;
out vec4 vColor;
out vec2 vUv;
flat out vec4 vKind;
out vec4 vFace;
out vec3 vLight;
out vec4 vHaze;
void main() {
  gl_Position = uViewProj * vec4(aPosition, 1.0);
  vec3 world = aPosition, n = aNormal;
  vColor = vec4(Linear(aColor.rgb), aColor.a);
  vUv = aUv0;
  vKind = aUv1;
  vFace = aUv2;

  float moon = saturate(dot(n, vec3(-0.80, 0.42, 0.42)) * 0.75 + 0.25);
  float other = saturate(dot(n, vec3(0.35, 0.1, -0.93)));
  float street = exp(-(world.y + 75.0) / 26.0);
  vLight = Srgb(62.0, 56.0, 100.0) + Srgb(214.0, 138.0, 184.0) * moon * moon + Srgb(70.0, 150.0, 185.0) * other * 0.5 + Srgb(214.0, 104.0, 150.0) * street * 0.5;

  vec3 to = world - uEye;
  float far = length(to);
  float drift = 1.0 + 0.22 * sin(world.x * 0.021 + uTime * 0.06) * sin(world.z * 0.017 - uTime * 0.045);
  float low = exp(-max(world.y + 62.0, 0.0) / 21.0) * (1.0 - exp(-far / 70.0)) * drift;
  float veil = 1.0 - exp(-max(far - 40.0, 0.0) / 460.0);
  vHaze.a = saturate(1.0 - (1.0 - veil) * (1.0 - saturate(low)));
  vHaze.rgb = HazeColour(to) * mix(0.5, 1.0, saturate(far / 420.0));
}
`;

const cityFragment = /* glsl */`
uniform sampler2D uAtlas;
in vec4 vColor;
in vec2 vUv;
flat in vec4 vKind;
in vec4 vFace;
in vec3 vLight;
in vec4 vHaze;
out vec4 oColor;

float Hash(vec2 p) {
  vec3 q = fract(p.xyx * 0.1031);
  q += dot(q, q.yzx + 33.33);
  return fract((q.x + q.y) * q.z);
}

vec3 Road(vec2 at) {
  float side = step(0.5, at.y);
  float lane = fract(at.y * 2.0);
  float speed = side > 0.5 ? 15.0 : -13.0;
  float run = at.x - uTime * speed;
  float two = floor(lane * 2.0);
  float slot = run / 34.0 + two * 0.37;
  float cell = floor(slot), t = fract(slot);
  if (side < 0.5) t = 1.0 - t;
  float there = step(0.28, Hash(vec2(cell, two + side * 7.0)));
  float stroke = ramp(0.25, 0.86, t) * ramp(0.93, 0.88, t) * there;
  float stripe = 1.0 - ramp(0.10, 0.34, abs(fract(lane * 2.0) - 0.5));
  vec3 paint = side > 0.5 ? Srgb(255.0, 214.0, 226.0) : Srgb(255.0, 58.0, 128.0);
  float edge = ramp(0.44, 0.47, abs(at.y - 0.5));
  float wet = ramp(0.0, 0.8, t) * ramp(1.0, 0.9, t) * there * (0.6 + 0.4 * sin(at.x * 0.7 + at.y * 9.0));
  return Srgb(38.0, 25.0, 58.0) + paint * ((stroke * 1.7 + 0.12) * stripe + wet * 0.16) + Srgb(255.0, 150.0, 200.0) * edge * 0.8;
}

void main() {
  vec3 color;
  vec2 wide = fwidth(vUv), pixel = max(fwidth(vFace.xy), 1e-4);
  vec2 dx = dFdx(vUv), dy = dFdy(vUv);
  // The kind is a whole number, kept in sixteen bits and then a float.
  float kind = floor(vKind.x + 0.5);
  if (kind > -0.5) {
    vec2 origin = vec2(mod(kind, 4.0), 3.0 - floor(kind / 4.0)) * 0.25;
    vec2 at = clamp(fract(vUv / 4.0), 0.004, 0.996) * 0.25;
    vec4 wall = textureGrad(uAtlas, origin + at, dx / 16.0, dy / 16.0);
    vec2 cell = floor(vUv) + vKind.y * 17.0;
    float dice = Hash(cell), tone = Hash(cell + 91.7);
    if (kind == 1.0) dice = mix(dice, Hash(cell.yy + vKind.y), 0.7);
    float blur = saturate(max(wide.x, wide.y) * 2.5 - 0.6);
    float lit = mix(ramp(vKind.z, vKind.z - 0.06, dice) * (0.45 + 0.75 * tone), vKind.z * 0.8, blur);
    lit *= 1.0 - 0.4 * step(0.93, tone) * (0.5 + 0.5 * sin(uTime * 1.9 + dice * 50.0) * sin(uTime * 0.7 + dice * 90.0));
    float pick = fract(tone * 7.3 + vKind.y * 0.61);
    vec3 lamp = pick < 0.42 ? Srgb(255.0, 200.0, 150.0) : pick < 0.68 ? Srgb(255.0, 128.0, 186.0) : pick < 0.92 ? Srgb(255.0, 224.0, 232.0) : Srgb(120.0, 222.0, 240.0);
    color = wall.rgb * vColor.rgb * vLight + wall.a * lit * lamp * vKind.w;
  } else if (kind > -1.5) color = textureGrad(uAtlas, vUv, dx, dy).rgb * vColor.rgb * mix(vLight, vec3(1.0), vKind.w);
  else if (kind > -2.5) color = Road(vUv);
  else {
    vec4 tube = textureGrad(uAtlas, vUv, dx, dy);
    vec3 gas = mix(vColor.rgb, Palette(vColor.b * 0.4 + vUv.y * 0.6 - uTime * 0.022) * 1.2, 0.75 * TRIP);
    color = Srgb(34.0, 20.0, 50.0) + gas * tube.a * vKind.w + tube.rgb * 0.45;
  }

  if (vColor.a > 0.0) {
    vec2 border = min(vFace.xy, vFace.zw - vFace.xy);
    vec2 outline = saturate((0.16 - border) / pixel + 0.5) * saturate(0.32 / pixel);
    color += max(outline.x, outline.y) * vColor.a * vLight * 0.65;
  }
  oColor = vec4(mix(color, vHaze.rgb, vHaze.a), 1.0);
}
`;

const waterVertex = /* glsl */`
layout(location = 0) in vec3 aPosition;
out vec3 vTo;
void main() {
  gl_Position = uViewProj * vec4(aPosition, 1.0);
  vTo = aPosition - uEye;
}
`;

const waterFragment = /* glsl */`
uniform sampler2D uView;
in vec3 vTo;
out vec4 oColor;
void main() {
  vec3 dir = normalize(vTo);
  float turn = atan(dir.z, -dir.x) * 57.29578, down = -asin(dir.y) * 57.29578;
  float near = max(down - 4.3, 0.0);
  float row = log2(down) * 26.0;
  float stir = TRIP;
  float sway = sin(turn * 0.9 + uTime * 0.23 + row * 0.31) * 1.7 + stir * 3.0 * sin(turn * 0.21 + row * 0.17 - uTime * 0.08) * sin(row * 0.23 + uTime * 0.06);
  float ripple = sin(row * 2.1 + sway + uTime * 0.9);
  float small = sin(row * 5.3 - sway * 1.6 + turn * 1.9 - uTime * 1.3);
  float calm = saturate(near * 0.8);
  vec2 at = vec2(turn + (ripple * 0.30 + small * 0.14 + stir * 1.6 * sin(sway * 0.7 + row * 0.4)) * calm, -4.2 + near * 0.95 + (ripple + small * 0.6) * (0.55 + 0.5 * stir) * calm);
  vec3 seen = texture(uView, vec2(at.x / 200.0 + 0.5, (at.y + 5.0) / 50.0), 1.4).rgb;
  vec3 deep = mix(Srgb(17.0, 16.0, 36.0), Srgb(36.0, 22.0, 48.0), Moonward(dir));
  vec3 color = mix(deep, seen, 0.55 - 0.25 * saturate(near / 14.0)) + seen * seen * 0.3;
  color += Palette(turn * 0.006 + row * 0.01 - uTime * 0.011) * dot(seen, vec3(0.5)) * (0.5 + 0.5 * ripple) * (0.03 + 0.45 * stir);

  float aside = abs(turn - 14.0 + (ripple * 0.7 + small * 0.5) * calm);
  float road = ramp(1.4 + near * 0.24, 0.3, aside);
  float dash = ramp(0.05, 0.75, ripple * 0.65 + small * 0.55 + 0.25);
  color += Srgb(214.0, 178.0, 190.0) * road * (0.08 + 0.4 * dash);
  color = mix(color, HazeColour(dir), 0.5 * exp(-near * 0.9));
  oColor = vec4(color, 1.0);
}
`;

// One triangle over the whole picture, at the far end of the depth.
const nightVertex = /* glsl */`
uniform vec3 uForward, uRight, uUp;
out vec3 vDir;
void main() {
  vec2 corner = vec2(gl_VertexID == 1 ? 3.0 : -1.0, gl_VertexID == 2 ? 3.0 : -1.0);
  gl_Position = vec4(corner, 1.0, 1.0);
  vDir = uForward + uRight * corner.x + uUp * corner.y;
}
`;

const nightFragment = /* glsl */`
uniform sampler2D uView;
in vec3 vDir;
out vec4 oColor;
void main() {
  vec3 dir = normalize(vDir);
  vec2 at = vec2(atan(dir.z, -dir.x), asin(dir.y)) * 57.29578;
  vec3 color = texture(uView, vec2(at.x / 200.0 + 0.5, (at.y + 5.0) / 50.0)).rgb;
  float t = uTime, strong = TRIP;
  float off = acos(clamp(dot(dir, vec3(-0.9567, 0.1668, 0.2385)), -1.0, 1.0)) * 57.29578;
  vec3 inner = (off - vec3(7.8, 8.0, 8.2)) / 0.45, outer = (off - vec3(21.7, 22.0, 22.35)) / 0.7;
  color += (exp(-inner * inner) * 0.5 + exp(-outer * outer)) * vec3(1.0, 0.72, 0.9) * 0.14 * strong * ramp(5.0, 13.0, at.y);
  float curtain = sin(at.x * 0.075 + 1.4 * sin(at.x * 0.031 + t * 0.045) + t * 0.017);
  float fold = pow(0.5 + 0.5 * curtain, 3.0) * (0.6 + 0.4 * sin(at.x * 0.9 + 2.5 * sin(at.y * 0.11 + t * 0.07)));
  color += Palette(at.x * 0.004 + at.y * 0.012 - t * 0.011) * fold * ramp(7.0, 24.0, at.y + 6.0 * curtain) * ramp(52.0, 30.0, at.y) * (0.02 + 0.24 * strong);
  oColor = vec4(Dithered(color, gl_FragCoord.xy), 1.0);
}
`;

const glassVertex = /* glsl */`
layout(location = 0) in vec3 aPosition;
out vec3 vWorld;
void main() {
  gl_Position = uViewProj * vec4(aPosition, 1.0);
  vWorld = aPosition;
}
`;

const glassFragment = mirrored + /* glsl */`
uniform sampler2D uView;
in vec3 vWorld;
out vec4 oColor;

vec3 Hash(vec2 p) {
  vec3 q = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
  q += dot(q, q.yxz + 33.33);
  return fract((q.xxy + q.yzz) * q.zyx);
}

vec4 Drop(vec2 at, float r, float pixel) {
  float away = length(at);
  float body = ramp(r + pixel, r - pixel, away);
  float rim = ramp(r * 0.7, r, away) * saturate(-at.y / r * 0.9 + 0.25);
  float spot = ramp(r * 0.42 + pixel, r * 0.42 - pixel, length(at - vec2(-0.3, 0.38) * r));
  return vec4(rim * 0.2 + spot * 0.16, 0.16, at / r) * body * saturate(r / pixel);
}

vec4 Standing(vec2 at, float size, float share, float largest, float pixel) {
  vec2 cell = floor(at / size);
  vec3 dice = Hash(cell + size * 1000.0), form = Hash(cell.yx + size * 3000.0);
  vec2 area = (cell + 0.5) * size;
  share *= saturate(0.5 + 0.8 * sin(area.x * 4.1 + 2.0 * sin(area.y * 2.3)) * sin(area.y * 3.7 + 1.6 * sin(area.x * 2.9 + 1.0)));
  if (dice.z > share) return vec4(0.0);
  float r = largest * mix(0.3, 1.0, form.x * form.x * form.x);
  vec2 off = at - (cell + 0.3 + 0.4 * dice.xy) * size;
  off.x += off.y * (form.y - 0.5) * 0.7 + r * 0.22 * sin(off.y / r * 2.4 + form.z * 6.28);
  off.y *= 0.95 - 0.35 * form.z;
  return Drop(off, r, pixel);
}

vec4 Running(vec2 at, float wide, float pixel) {
  const float Tall = 2.2;
  float column = floor(at.x / wide);
  vec3 dice = Hash(vec2(column, wide * 100.0));
  float fallen = uTime * (0.06 + 0.10 * dice.x) + dice.y * 9.0;
  float y = at.y + fallen + 0.16 * sin(fallen * 5.5);
  float turn = floor(y / Tall);
  vec3 now = Hash(vec2(column, turn));
  vec4 drop = vec4(0.0);
  if (now.z < 0.6) {
    float r = 0.0035 + 0.002 * now.y;
    float aside = at.x - (column + 0.3 + 0.4 * now.x) * wide - 0.012 * sin(at.y * 7.0 + now.y * 9.0) - 0.005 * sin(at.y * 19.0);
    float above = y - (turn + 0.12) * Tall;
    drop = Drop(vec2(aside * (1.0 + 0.5 * saturate(above / r)), above * 0.7), r, pixel);

    float trail = ramp(0.0, 0.02, above) * ramp(1.3, 0.1, above);
    float path = max(r * 0.55 * trail, 0.0001);
    drop += vec4(0.03, 0.045, aside / path * 0.6, 0.0) * ramp(path + pixel, path - pixel, abs(aside)) * trail * saturate(path / pixel);

    float row = floor(at.y / 0.045);
    vec3 bead = Hash(vec2(row, column + turn * 7.0));
    if (bead.z > 0.5) drop += Drop(vec2(aside + (bead.x - 0.5) * r, at.y - (row + 0.5) * 0.045), max(r * (0.2 + 0.45 * bead.y) * trail, 0.0001), pixel) * trail;
  }
  return drop;
}

void main() {
  vec2 at = vWorld.zy;
  float pixel = max(length(fwidth(at)) * 0.6, 0.0004);
  vec4 wet = Standing(at, 0.03, 0.3, 0.0042, pixel) + Running(at, 0.19, pixel);
#ifndef MOBILE
  wet += Standing(at + 0.037, 0.012, 0.5, 0.0018, pixel);
#endif

  vec3 view = normalize(vWorld - uEye);
  wet.xy *= 1.0 - 0.85 * ramp(0.9970, 0.9988, dot(view, vec3(-0.9567, 0.1668, 0.2385)));
  vec3 hit = RoomHit(vWorld, vec3(-view.x, view.y, view.z));
  float grazing = 1.0 - saturate(abs(view.x));
  vec3 room = Reflection(hit, 0.5) * (0.015 + 0.3 * grazing * grazing * grazing);

  vec3 color = room + wet.x * vec3(1.0, 0.62, 0.80) * 0.75;
  float cover = saturate(wet.y);
  if (cover > 0.01) {
    vec3 through = normalize(vec3(view.x, view.y - wet.w * 0.55, view.z - wet.z * 0.7));
    vec2 far = vec2(atan(through.z, -through.x), asin(through.y)) * 57.29578;
    float lens = saturate(wet.y / 0.16) * 0.5;
    // The third level of the far view at its full size, which is 8192 wide.
    vec3 seen = textureLod(uView, vec2(far.x / 200.0 + 0.5, saturate((far.y + 5.0) / 50.0)), log2(float(textureSize(uView, 0).x)) - 10.0).rgb;
    if (TRIP > 0.0) {
      vec3 split = Palette(wet.z * 0.35 + wet.w * 0.2 + at.x * 0.3 - uTime * 0.02);
      seen = mix(seen, (seen + dot(seen, vec3(0.6))) * split * 1.6, 0.8 * TRIP);
    }
    color += seen * lens * 1.25;
    cover = max(cover, lens);
  }
  oColor = vec4(color, cover);
}
`;

// What plays on the screen: one slow drift through folded mirrors, a tunnel and running colour, in the colours of the room.
// Nothing in it flickers: the fastest part turns once in five seconds. uTime is the clock of the player and uSeed the number
// of the trip, which changes its mirrors, its colours and where it starts.
const tripVertex = /* glsl */`
out vec2 vUv;
void main() {
  vec2 corner = vec2(gl_VertexID == 1 ? 3.0 : -1.0, gl_VertexID == 2 ? 3.0 : -1.0);
  gl_Position = vec4(corner, 0.0, 1.0);
  vUv = corner * 0.5 + 0.5;
}
`;

const tripFragment = /* glsl */`
uniform float uSeed, uFade;
in vec2 vUv;
out vec4 oColor;

#ifdef MOBILE
const int Folds = 3;
#else
const int Folds = 4;
#endif

mat2 Turned(float angle) { return mat2(cos(angle), -sin(angle), sin(angle), cos(angle)); }

// The outline of the mascot: negative inside a triangle that points to the right, as the key that plays.
float Body(vec2 p) {
  const vec2 a = vec2(-0.33, 0.37), b = vec2(0.39, 0.0), c = vec2(-0.33, -0.37);
  vec2 ab = b - a, bc = c - b, ca = a - c, pa = p - a, pb = p - b, pc = p - c;
  vec2 da = pa - ab * saturate(dot(pa, ab) / dot(ab, ab));
  vec2 db = pb - bc * saturate(dot(pb, bc) / dot(bc, bc));
  vec2 dc = pc - ca * saturate(dot(pc, ca) / dot(ca, ca));
  float away = sqrt(min(dot(da, da), min(dot(db, db), dot(dc, dc))));
  bool inside = ab.x * pa.y < ab.y * pa.x && bc.x * pb.y < bc.y * pb.x && ca.x * pc.y < ca.y * pc.x;
  return (inside ? -away : away) - 0.09;
}

// The mascot of asoyon, whose eyes have begun to turn. soft is the width of a pixel.
vec4 Mascot(vec2 p, float t, float soft) {
  float body = Body(p);
  vec3 color = mix(Srgb(255.0, 116.0, 176.0), Srgb(255.0, 159.0, 202.0), ramp(-0.42, 0.05, p.y));
  float lid = 1.0 - 0.9 * ramp(0.985, 1.0, sin(t * 0.83));
  vec2 eye = vec2(abs(p.x + 0.042) - 0.156, p.y - 0.04) / vec2(0.073, 0.104 * lid);
  float box = max(abs(eye.x), abs(eye.y));
  float spiral = 0.5 + 0.5 * sin(atan(eye.y, eye.x * sign(p.x + 0.042)) + length(eye) * 7.0 - t * 1.2);
  vec3 iris = mix(Srgb(56.0, 32.0, 63.0), Palette(0.02 * t + 0.3 * length(eye)), 0.75 * ramp(0.35, 0.75, spiral));
  color = mix(color, iris, ramp(1.0 + 12.0 * soft, 1.0 - 12.0 * soft, box));
  vec2 shine = abs(eye - vec2(-0.42 * sign(p.x + 0.042), 0.36)) - vec2(0.24, 0.28);
  color = mix(color, vec3(1.0), ramp(12.0 * soft, -12.0 * soft, max(shine.x, shine.y)) * step(box, 1.0));
  return vec4(color, ramp(soft, -soft, body));
}

void main() {
  float t = uTime, seed = uSeed * 7.31;
  vec2 p = (vUv - 0.5) * vec2(3.5556, 2.0);
  vec2 q = Turned(0.035 * t + 0.5 * sin(0.031 * t + seed)) * p * (1.0 + 0.18 * sin(0.043 * t + seed * 1.3));
  float r = length(q);

  // Three to six mirrors around the middle. Their edges meet, so the picture has no seam where they come and go.
  float slice = 3.14159265 / (3.0 + floor(fract(uSeed * 0.381966 + 0.4) * 4.0));
  float turn = abs(mod(atan(q.y, q.x), 2.0 * slice) - slice);
  float mirrors = ramp(-0.35, 0.45, sin(0.037 * t + seed * 1.7));
  float tunnel = ramp(0.05, 0.85, sin(0.023 * t + seed * 2.3 + 2.0));
  q = mix(q, r * vec2(cos(turn), sin(turn)), mirrors);
  float along = 0.55 / (r + 0.13) + 0.11 * t;
  q = mix(q * 1.25, vec2(turn / slice * 1.5, along), tunnel);

  for (int i = 0; i < Folds; i++) {
    float fine = 1.0 + 1.15 * float(i);
    q += 0.5 / fine * sin(q.yx * fine * 1.2 + t * (0.06 + 0.025 * float(i)) * vec2(1.0, -1.3) + seed + 1.9 * float(i));
  }
  float ink = sin(q.x * 1.5 + 1.2 * sin(q.y * 1.1 + 0.05 * t)) + sin(q.y * 1.8 - 0.9 * sin(q.x * 0.8 - 0.04 * t));
  float hue = ink * 0.15 + 0.011 * t + uSeed * 0.21;
  float band = 0.5 + 0.5 * sin(ink * 3.1 + 0.11 * t);
  vec3 color = Palette(hue) * (0.05 + 0.5 * band * band);
  color += Palette(hue + 0.36) * exp(-abs(sin(ink * 1.55 + 0.07 * t)) * 8.0) * 0.45;
  color += Palette(hue + 0.68) * exp(-abs(sin(ink * 4.65 - 0.05 * t + q.x)) * 11.0) * 0.16;
  // Rings come up the tunnel, and a light waits at its end.
  color *= mix(1.0, saturate(r * 1.5 + 0.1) * (0.75 + 0.5 * pow(0.5 + 0.5 * sin(5.0 * along), 3.0)), tunnel);
  color += Palette(0.5 + 0.013 * t) * tunnel * 0.2 * exp(-r * r * 12.0);

  // Now and then the mascot drifts through from one side to the other, and the colours keep its shape for a while.
  float visit = t / 67.0 + 0.3, number = floor(visit), soft = fwidth(p.y) / 0.62;
  float across = (fract(visit) - 0.7) / 0.3;
  if (across > 0.0 && across < 1.0) {
    float side = mod(number + uSeed, 2.0) < 0.5 ? 1.0 : -1.0;
    for (int i = 3; i >= 0; i--) {
      float past = across - 0.022 * float(i);
      vec2 at = vec2(side * mix(-2.5, 2.5, past), 0.38 * sin(past * 5.0 + number * 2.1));
      vec2 local = Turned(0.3 * sin(past * 9.0 + number)) * (p - at) / 0.62;
      local.x *= side;
      local += 0.025 * sin(local.yx * 7.0 + 0.5 * t);
      if (max(abs(local.x), abs(local.y)) > 0.75) continue;
      if (i > 0) color = mix(color, Palette(hue + 0.2 * float(i)) * 0.6, 0.22 * ramp(0.02, -0.02, Body(local)));
      else {
        vec4 mascot = Mascot(local, t, soft);
        color = mix(color, mascot.rgb * 0.85, mascot.a);
      }
    }
  }
  color *= (1.0 - 0.07 * dot(p, p)) * uFade;
  oColor = vec4(color, 1.0);
}
`;

// A line around what the visitor can use, as VRChat draws it: a few pixels wide whatever the distance, and soft outside.
// uBox is half the width, half the height and the corner of the box, and aUv0 the place from its middle.
const outlineVertex = /* glsl */`
layout(location = 0) in vec3 aPosition;
layout(location = 3) in vec2 aUv0;
out vec2 vAt;
void main() {
  gl_Position = uViewProj * vec4(aPosition, 1.0);
  vAt = aUv0;
}
`;

const outlineFragment = /* glsl */`
uniform vec3 uBox;
in vec2 vAt;
out vec4 oColor;
void main() {
  vec2 past = abs(vAt) - uBox.xy + uBox.z;
  float away = length(max(past, 0.0)) + min(max(past.x, past.y), 0.0) - uBox.z;
  float pixels = away / max(length(vec2(dFdx(away), dFdy(away))), 1e-6);
  oColor = vec4(Srgb(79.0, 195.0, 255.0), saturate(pixels + 0.5) * ramp(6.0, 2.0, pixels));
}
`;

// The screen and the controls: a picture as it is.
const cardVertex = /* glsl */`
layout(location = 0) in vec3 aPosition;
layout(location = 3) in vec2 aUv0;
out vec2 vUv;
void main() {
  gl_Position = uViewProj * vec4(aPosition, 1.0);
  vUv = aUv0;
}
`;

const cardFragment = /* glsl */`
uniform sampler2D uPicture;
in vec2 vUv;
out vec4 oColor;
void main() {
  oColor = texture(uPicture, vUv);
}
`;

// The room is drawn into a buffer that blends as Unity does, in linear light. This turns it into the colours of the screen.
const presentVertex = /* glsl */`
void main() {
  gl_Position = vec4(gl_VertexID == 1 ? 3.0 : -1.0, gl_VertexID == 2 ? 3.0 : -1.0, 0.0, 1.0);
}
`;

const presentFragment = /* glsl */`
uniform sampler2D uPicture;
out vec4 oColor;
void main() {
  vec3 c = texelFetch(uPicture, ivec2(gl_FragCoord.xy), 0).rgb;
  oColor = vec4(mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c)), 1.0);
}
`;

export const sources = {
  room: [roomVertex, roomFragment],
  glow: [glowVertex, glowFragment],
  halo: [haloVertex, haloFragment],
  city: [cityVertex, cityFragment],
  water: [waterVertex, waterFragment],
  night: [nightVertex, nightFragment],
  glass: [glassVertex, glassFragment],
  trip: [tripVertex, tripFragment],
  outline: [outlineVertex, outlineFragment],
  card: [cardVertex, cardFragment],
  present: [presentVertex, presentFragment],
};

// defines: names to switch on, as FLOOR and LIGHTMAP of the room.
export function source(name, defines) {
  const start = head.replace('\n', '\n' + defines.map(define => `#define ${define}\n`).join(''));
  return sources[name].map(body => start + body);
}
