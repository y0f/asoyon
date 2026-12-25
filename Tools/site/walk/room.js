// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// Loads the demo room that AsoDemoWeb.cs exported and draws it as Unity does: eight shapes, the sky, the screen and its controls.

import { source } from './shaders.js';

const SLOTS = { position: 0, normal: 1, color: 2, uv0: 3, uv1: 4, uv2: 5, uv3: 6 };
const STORED = { u16: Uint16Array, i8: Int8Array, u8: Uint8Array, f32: Float32Array };
// The texture unit of each picture; the samplers of the shaders have these names.
const UNITS = { uAtlas: 0, uLight: 1, uScreen: 2, uRoom: 3, uRoomDark: 4, uView: 5, uControls: 6, uFrame: 7 };
const NEAR = 0.05, FAR = 3000;

function program(gl, name, defines = []) {
  const [vertex, fragment] = source(name, defines);
  const handle = gl.createProgram();
  for (const [type, text] of [[gl.VERTEX_SHADER, vertex], [gl.FRAGMENT_SHADER, fragment]]) {
    const shader = gl.createShader(type);
    gl.shaderSource(shader, text);
    gl.compileShader(shader);
    if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) throw new Error(`${name}: ${gl.getShaderInfoLog(shader)}`);
    gl.attachShader(handle, shader);
  }
  gl.linkProgram(handle);
  if (!gl.getProgramParameter(handle, gl.LINK_STATUS)) throw new Error(`${name}: ${gl.getProgramInfoLog(handle)}`);
  const places = new Map();
  const at = uniform => {
    if (!places.has(uniform)) places.set(uniform, gl.getUniformLocation(handle, uniform));
    return places.get(uniform);
  };
  gl.useProgram(handle);
  for (const [sampler, unit] of Object.entries(UNITS)) gl.uniform1i(at(sampler), unit);
  return { handle, at };
}

async function picture(url) {
  const image = new Image();
  image.src = url;
  await image.decode();
  return image;
}

function filtered(gl, target) {
  gl.generateMipmap(target);
  gl.texParameteri(target, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
  gl.texParameteri(target, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
  gl.texParameteri(target, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
}

// colours: the picture holds sRGB colours, which the card turns into linear light. The light map holds numbers.
async function texture(gl, unit, url, colours = true) {
  const image = await picture(url);
  gl.activeTexture(gl.TEXTURE0 + unit);
  gl.bindTexture(gl.TEXTURE_2D, gl.createTexture());
  gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, true);
  gl.texImage2D(gl.TEXTURE_2D, 0, colours ? gl.SRGB8_ALPHA8 : gl.RGBA8, gl.RGBA, gl.UNSIGNED_BYTE, image);
  filtered(gl, gl.TEXTURE_2D);
}

// Six faces side by side, as Unity reads a reflection from one file.
async function cube(gl, unit, url) {
  const image = await picture(url);
  const size = image.height;
  const face = document.createElement('canvas');
  face.width = face.height = size;
  const pen = face.getContext('2d');
  gl.activeTexture(gl.TEXTURE0 + unit);
  gl.bindTexture(gl.TEXTURE_CUBE_MAP, gl.createTexture());
  gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, false);
  for (let i = 0; i < 6; i++) {
    pen.drawImage(image, -i * size, 0);
    gl.texImage2D(gl.TEXTURE_CUBE_MAP_POSITIVE_X + i, 0, gl.SRGB8_ALPHA8, gl.RGBA, gl.UNSIGNED_BYTE, face);
  }
  filtered(gl, gl.TEXTURE_CUBE_MAP);
}

function column(gl, slot, size, values) {
  gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
  gl.bufferData(gl.ARRAY_BUFFER, values, gl.STATIC_DRAW);
  gl.enableVertexAttribArray(slot);
  gl.vertexAttribPointer(slot, size, gl.FLOAT, false, 0, 0);
}

function shape(gl, bytes, described) {
  const array = gl.createVertexArray();
  gl.bindVertexArray(array);
  for (const channel of described.channels) {
    const stored = new STORED[channel.type](bytes, channel.offset, described.vertices * channel.size);
    const values = new Float32Array(stored.length);
    for (let i = 0; i < stored.length; i++) values[i] = stored[i] * channel.scale[i % channel.size] + channel.bias[i % channel.size];
    column(gl, SLOTS[channel.name], channel.size, values);
  }
  const wide = described.indexBytes === 4;
  gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, gl.createBuffer());
  gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new (wide ? Uint32Array : Uint16Array)(bytes, described.indexOffset, described.indexCount), gl.STATIC_DRAW);
  return { array, count: described.indexCount, type: wide ? gl.UNSIGNED_INT : gl.UNSIGNED_SHORT };
}

function card(gl, { center, right, up }) {
  const corner = (x, y) => [center.x + x * right.x + y * up.x, center.y + x * right.y + y * up.y, center.z + x * right.z + y * up.z];
  const array = gl.createVertexArray();
  gl.bindVertexArray(array);
  column(gl, SLOTS.position, 3, new Float32Array([...corner(-1, -1), ...corner(-1, 1), ...corner(1, 1), ...corner(1, -1)]));
  column(gl, SLOTS.uv0, 2, new Float32Array([0, 0, 0, 1, 1, 1, 1, 0]));
  return array;
}

export async function load(gl, base, mobile) {
  const manifest = await (await fetch(base + 'room.json')).json();
  const packed = await fetch(base + manifest.shapesFile);
  const [bytes] = await Promise.all([
    new Response(packed.body.pipeThrough(new DecompressionStream('gzip'))).arrayBuffer(),
    texture(gl, UNITS.uAtlas, base + 'atlas.webp'),
    texture(gl, UNITS.uLight, base + 'light.webp', false),
    texture(gl, UNITS.uScreen, base + 'film.webp'),
    cube(gl, UNITS.uRoom, base + 'room.webp'),
    cube(gl, UNITS.uRoomDark, base + 'room-dark.webp'),
    texture(gl, UNITS.uView, base + 'view.webp'),
    texture(gl, UNITS.uControls, base + 'controls.webp'),
  ]);
  const sharp = gl.getExtension('EXT_texture_filter_anisotropic');
  if (sharp) {
    gl.activeTexture(gl.TEXTURE0 + UNITS.uAtlas);
    gl.texParameterf(gl.TEXTURE_2D, sharp.TEXTURE_MAX_ANISOTROPY_EXT, 4);
  }

  const defines = mobile ? ['MOBILE'] : [];
  const programs = {
    Floor: program(gl, 'room', [...defines, 'FLOOR', 'LIGHTMAP']),
    Room: program(gl, 'room', [...defines, 'LIGHTMAP']),
    Props: program(gl, 'room', defines),
    Glow: program(gl, 'glow', defines),
    City: program(gl, 'city'),
    Water: program(gl, 'water'),
    Glass: program(gl, 'glass', defines),
    Halo: program(gl, 'halo'),
    night: program(gl, 'night'),
    card: program(gl, 'card'),
    present: program(gl, 'present'),
  };
  for (const name of ['Floor', 'Room', 'Props']) {
    const { handle, at } = programs[name];
    gl.useProgram(handle);
    gl.uniform3f(at('uScreenCenter'), manifest.screen.center.x, manifest.screen.center.y, manifest.screen.center.z);
    gl.uniform3f(at('uScreenRight'), manifest.screen.right.x, manifest.screen.right.y, manifest.screen.right.z);
    gl.uniform3f(at('uScreenUp'), manifest.screen.up.x, manifest.screen.up.y, manifest.screen.up.z);
    gl.uniform1f(at('uScreenLight'), manifest.screenLight);
    gl.uniform1f(at('uScreenMirror'), manifest.screenMirror);
    gl.uniform1f(at('uLightRange'), manifest.lightRange);
  }

  const shapes = {};
  for (const described of manifest.shapes) {
    // Props take their light from the vertices, the rest of the room from the light map.
    const lit = described.channels.some(channel => channel.name === 'uv1');
    shapes[described.name] = { ...shape(gl, bytes, described), program: programs[described.material === 'Room' && !lit ? 'Props' : described.material] };
  }
  const screen = card(gl, manifest.screen), controls = card(gl, manifest.controls);
  const empty = gl.createVertexArray();

  // Unity blends in linear light. A canvas does not, so the room is drawn into a buffer that does.
  const drawn = gl.createFramebuffer(), shown = gl.createFramebuffer();
  const colour = gl.createRenderbuffer(), depth = gl.createRenderbuffer(), frame = gl.createTexture();
  const samples = Math.min(4, gl.getParameter(gl.MAX_SAMPLES));
  let wide = 0, high = 0;
  function resize() {
    wide = gl.drawingBufferWidth;
    high = gl.drawingBufferHeight;
    gl.bindFramebuffer(gl.FRAMEBUFFER, drawn);
    gl.bindRenderbuffer(gl.RENDERBUFFER, colour);
    gl.renderbufferStorageMultisample(gl.RENDERBUFFER, samples, gl.SRGB8_ALPHA8, wide, high);
    gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.RENDERBUFFER, colour);
    gl.bindRenderbuffer(gl.RENDERBUFFER, depth);
    gl.renderbufferStorageMultisample(gl.RENDERBUFFER, samples, gl.DEPTH_COMPONENT24, wide, high);
    gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.RENDERBUFFER, depth);
    gl.bindFramebuffer(gl.FRAMEBUFFER, shown);
    gl.activeTexture(gl.TEXTURE0 + UNITS.uFrame);
    gl.bindTexture(gl.TEXTURE_2D, frame);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.SRGB8_ALPHA8, wide, high, 0, gl.RGBA, gl.UNSIGNED_BYTE, null);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, frame, 0);
  }

  // eye: where the viewer stands. turn and tilt: where they look, in radians from +z and from level. angle: the height of the view.
  // lit and plain: the two numbers of the light switch.
  function draw({ eye, turn, tilt, angle, time, lit, plain }) {
    if (wide !== gl.drawingBufferWidth || high !== gl.drawingBufferHeight) resize();
    const forward = [Math.sin(turn) * Math.cos(tilt), Math.sin(tilt), Math.cos(turn) * Math.cos(tilt)];
    const right = [Math.cos(turn), 0, -Math.sin(turn)];
    const up = [-Math.sin(turn) * Math.sin(tilt), Math.cos(tilt), -Math.cos(turn) * Math.sin(tilt)];
    const tall = Math.tan(angle / 2), broad = tall * wide / high;
    const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
    const row = (axis, by) => [axis[0] * by, axis[1] * by, axis[2] * by, -dot(axis, eye) * by];
    // Left-handed as the room: x to the right, y up, z into the picture.
    const x = row(right, 1 / broad), y = row(up, 1 / tall), w = row(forward, 1), z = row(forward, (FAR + NEAR) / (FAR - NEAR));
    z[3] -= 2 * FAR * NEAR / (FAR - NEAR);
    const matrix = new Float32Array([x[0], y[0], z[0], w[0], x[1], y[1], z[1], w[1], x[2], y[2], z[2], w[2], x[3], y[3], z[3], w[3]]);

    function use({ handle, at }) {
      gl.useProgram(handle);
      gl.uniformMatrix4fv(at('uViewProj'), false, matrix);
      gl.uniform3fv(at('uEye'), eye);
      gl.uniform1f(at('uTime'), time);
      gl.uniform1f(at('uLit'), lit);
      gl.uniform1f(at('uPlain'), plain);
      return at;
    }
    function shapeOf(name) {
      const { array, count, type, program } = shapes[name];
      use(program);
      gl.bindVertexArray(array);
      gl.drawElements(gl.TRIANGLES, count, type, 0);
    }
    function cardOf(array, unit) {
      gl.uniform1i(use(programs.card)('uPicture'), unit);
      gl.bindVertexArray(array);
      gl.drawArrays(gl.TRIANGLE_FAN, 0, 4);
    }

    gl.bindFramebuffer(gl.FRAMEBUFFER, drawn);
    gl.viewport(0, 0, wide, high);
    gl.enable(gl.DEPTH_TEST);
    gl.depthFunc(gl.LEQUAL);
    gl.depthMask(true);
    gl.disable(gl.BLEND);
    gl.clear(gl.DEPTH_BUFFER_BIT);
    // Unity's triangles run clockwise.
    gl.frontFace(gl.CW);
    gl.enable(gl.CULL_FACE);
    for (const name of ['Interior', 'Props', 'Floor', 'Lamps', 'Houses', 'Water']) shapeOf(name);
    gl.disable(gl.CULL_FACE);
    cardOf(screen, UNITS.uScreen);

    gl.depthMask(false);
    const at = use(programs.night);
    gl.uniform3fv(at('uForward'), forward);
    gl.uniform3f(at('uRight'), right[0] * broad, right[1] * broad, right[2] * broad);
    gl.uniform3f(at('uUp'), up[0] * tall, up[1] * tall, up[2] * tall);
    gl.bindVertexArray(empty);
    gl.drawArrays(gl.TRIANGLES, 0, 3);

    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
    gl.enable(gl.CULL_FACE);
    shapeOf('Glass');
    gl.disable(gl.CULL_FACE);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    cardOf(controls, UNITS.uControls);
    gl.blendFunc(gl.ONE, gl.ONE);
    shapeOf('Halos');
    gl.disable(gl.BLEND);

    gl.bindFramebuffer(gl.READ_FRAMEBUFFER, drawn);
    gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, shown);
    gl.blitFramebuffer(0, 0, wide, high, 0, 0, wide, high, gl.COLOR_BUFFER_BIT, gl.NEAREST);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    gl.disable(gl.DEPTH_TEST);
    gl.useProgram(programs.present.handle);
    gl.uniform1i(programs.present.at('uPicture'), UNITS.uFrame);
    gl.bindVertexArray(empty);
    gl.drawArrays(gl.TRIANGLES, 0, 3);
  }

  return { manifest, draw };
}
