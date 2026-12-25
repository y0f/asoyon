// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// The walk through the demo room: the page around the picture, the keys, the mouse and the thumbs, and where a visitor may stand.

import { load } from './room.js';

const EYE = 1.6, BODY = 0.25, WALK = 2, RUN = 4, FADE = 1.8;
// What the switch says it does next, as in the room: black light, lit, dark.
const NEXT = ['Lights on', 'Lights off', 'Black light'];

const box = document.querySelector('.walk');
const canvas = box.querySelector('canvas');
const start = box.querySelector('.walk-start');
const note = box.querySelector('.walk-note');
const hint = box.querySelector('.walk-hint');
const lamp = box.querySelector('.walk-light');
const full = document.querySelector('.walk-full');
const touch = matchMedia('(pointer: coarse)').matches;

// ?view=x,y,z,x,y,z,angle,light,seconds shows one still and nothing else: from where, at what, how wide in degrees, the state of
// the light and the time. It is how the walk is compared with pictures from Unity.
const still = new URLSearchParams(location.search).get('view')?.split(',').map(Number);

// The room is drawn into a buffer of its own with four samples a pixel, so the canvas needs none.
const gl = canvas.getContext('webgl2', { antialias: false, alpha: false, powerPreference: 'high-performance' });
if (!gl || !('DecompressionStream' in window)) note.textContent = 'The walk needs WebGL 2, which this browser does not offer.';
else if (matchMedia('(prefers-reduced-motion: reduce)').matches && !still) note.textContent = 'The room never stands still, so the walk stays off while your system asks for less motion.';
else {
  note.hidden = true;
  start.hidden = false;
  start.addEventListener('click', begin);
  // The page counts as loaded once the still is drawn, which is when a headless browser takes its picture.
  if (still) {
    document.body.classList.add('walk-still');
    await begin();
  }
}

async function begin() {
  start.disabled = true;
  start.textContent = 'Loading the room';
  let room;
  try {
    room = await load(gl, new URL('walk/', location.href).href, touch);
  } catch (error) {
    console.error(error);
    start.hidden = true;
    note.hidden = false;
    note.textContent = 'The room could not be loaded.';
    return;
  }
  if (still) await room.sharpened;
  box.classList.add('walk-on');
  if (!still) {
    room.sharpened.catch(console.error);
    canvas.focus();
    // The click on the start button still counts when the room loaded quickly. Otherwise a click on the room catches the mouse.
    if (!touch) catchMouse();
  }
  run(room);
}

// Refused within a second of Escape, and then the next click asks again.
function catchMouse() {
  Promise.resolve(canvas.requestPointerLock()).catch(() => {});
}

function run(room) {
  const { manifest } = room;
  const eye = [manifest.spawn.x, EYE, manifest.spawn.z];
  let turn = manifest.spawnTurn * Math.PI / 180, tilt = 0, angle = 70;
  let state = 0, lamps = 0, plain = 0;
  const speed = [0, 0], keys = new Set(), stick = { id: null, x: 0, y: 0 }, look = { id: null };

  if (still) {
    const [x, y, z, atX, atY, atZ, wide, light, seconds] = still;
    eye.splice(0, 3, x, y, z);
    turn = Math.atan2(atX - x, atZ - z);
    tilt = Math.atan2(atY - y, Math.hypot(atX - x, atZ - z));
    angle = wide;
    state = light;
    lamps = state === 1 ? 1 : 0;
    plain = state === 0 ? 0 : 1;
  }

  function press() {
    state = (state + 1) % 3;
    lamp.textContent = NEXT[state];
  }

  // The switch is a ball on the wall beside the door, as far away as an arm and a half reaches in VRChat.
  function aimed() {
    const to = [manifest.lightSwitch.x - eye[0], manifest.lightSwitch.y - eye[1], manifest.lightSwitch.z - eye[2]];
    const along = to[0] * Math.sin(turn) * Math.cos(tilt) + to[1] * Math.sin(tilt) + to[2] * Math.cos(turn) * Math.cos(tilt);
    const away = to[0] * to[0] + to[1] * to[1] + to[2] * to[2];
    return along > 0 && along < manifest.lightSwitchReach && away - along * along < (2 * manifest.lightSwitchRadius) ** 2;
  }

  function turnBy(x, y, per) {
    turn += x * per;
    tilt = Math.max(-1.5, Math.min(1.5, tilt - y * per));
  }

  let fading;
  function say(text) {
    hint.textContent = text;
    hint.classList.remove('walk-faded');
    clearTimeout(fading);
    fading = setTimeout(() => hint.classList.add('walk-faded'), 8000);
  }

  canvas.addEventListener('click', event => {
    if (touch || event.pointerType === 'touch') return;
    if (document.pointerLockElement !== canvas) catchMouse();
    else if (aimed()) press();
  });
  document.addEventListener('pointerlockchange', () => {
    const locked = document.pointerLockElement === canvas;
    box.classList.toggle('walk-locked', locked);
    say(locked ? 'W A S D or the arrow keys walk, Shift is faster, E is the light switch, Esc frees the mouse.' : 'Click the room to look around again.');
  });
  document.addEventListener('mousemove', event => {
    if (document.pointerLockElement === canvas) turnBy(event.movementX, event.movementY, 0.0022);
  });
  // The keys walk wherever the page is, except on a link or a button of its own, where they belong to that.
  const walking = () => [canvas, document.body, null].includes(document.activeElement);
  document.addEventListener('keydown', event => {
    if (!walking() || event.ctrlKey || event.altKey || event.metaKey) return;
    if (event.code === 'KeyE') {
      if (!event.repeat) press();
    } else if (/^(Key[WASD]|Arrow|Shift)/.test(event.code)) keys.add(event.code);
    else return;
    event.preventDefault();
  });
  document.addEventListener('keyup', event => keys.delete(event.code));
  window.addEventListener('blur', () => keys.clear());
  // A button pressed with the mouse or a finger gives the keys back to the room. Pressed with a key, it keeps them.
  const back = event => event.detail && canvas.focus();
  lamp.addEventListener('click', event => {
    press();
    back(event);
  });
  lamp.textContent = NEXT[state];

  // The left half of the picture is a stick that moves, the right half turns the head. A mouse that the browser does not
  // let the page catch turns the head while its button is held.
  canvas.addEventListener('pointerdown', event => {
    if (event.pointerType !== 'touch' && document.pointerLockElement === canvas) return;
    const half = event.pointerType === 'touch' && event.offsetX < canvas.clientWidth / 2 ? stick : look;
    if (half.id !== null) return;
    Object.assign(half, { id: event.pointerId, fromX: event.clientX, fromY: event.clientY, x: 0, y: 0 });
    canvas.setPointerCapture(event.pointerId);
  });
  canvas.addEventListener('pointermove', event => {
    if (event.pointerId === stick.id) {
      stick.x = Math.max(-1, Math.min(1, (event.clientX - stick.fromX) / 50));
      stick.y = Math.max(-1, Math.min(1, (stick.fromY - event.clientY) / 50));
    } else if (event.pointerId === look.id) {
      turnBy(event.clientX - look.fromX, event.clientY - look.fromY, 0.005);
      Object.assign(look, { fromX: event.clientX, fromY: event.clientY });
    }
  });
  for (const type of ['pointerup', 'pointercancel']) {
    canvas.addEventListener(type, event => {
      for (const half of [stick, look]) if (event.pointerId === half.id) Object.assign(half, { id: null, x: 0, y: 0 });
    });
  }

  if (document.fullscreenEnabled) {
    full.hidden = false;
    full.addEventListener('click', event => {
      if (document.fullscreenElement) document.exitFullscreen();
      else document.documentElement.requestFullscreen().catch(() => {});
      back(event);
    });
    document.addEventListener('fullscreenchange', () => full.textContent = document.fullscreenElement ? 'Leave full screen' : 'Full screen');
  }

  function walk(seconds) {
    const held = (...codes) => codes.some(code => keys.has(code)) ? 1 : 0;
    // The arrows turn, so that the keyboard alone gets everywhere.
    turn += (held('ArrowRight') - held('ArrowLeft')) * 1.8 * seconds;
    let ahead = held('KeyW', 'ArrowUp') - held('KeyS', 'ArrowDown') + stick.y, aside = held('KeyD') - held('KeyA') + stick.x;
    const pace = (held('ShiftLeft', 'ShiftRight') ? RUN : WALK) / Math.max(1, Math.hypot(ahead, aside));
    const wanted = [(ahead * Math.sin(turn) + aside * Math.cos(turn)) * pace, (ahead * Math.cos(turn) - aside * Math.sin(turn)) * pace];
    const gain = 1 - Math.exp(-seconds * 10);
    for (const axis of [0, 1]) {
      speed[axis] += (wanted[axis] - speed[axis]) * gain;
      eye[axis * 2] += speed[axis] * seconds;
    }
    // Out of each thing by the shorter way, then back between the walls.
    for (const { center, size } of manifest.boxes) {
      const x = eye[0] - center.x, z = eye[2] - center.z, deepX = size.x / 2 + BODY - Math.abs(x), deepZ = size.z / 2 + BODY - Math.abs(z);
      if (deepX <= 0 || deepZ <= 0) continue;
      if (deepX < deepZ) eye[0] += Math.sign(x) * deepX;
      else eye[2] += Math.sign(z) * deepZ;
    }
    eye[0] = Math.max(manifest.floorMin.x + BODY, Math.min(manifest.floorMax.x - BODY, eye[0]));
    eye[2] = Math.max(manifest.floorMin.z + BODY, Math.min(manifest.floorMax.z - BODY, eye[2]));
  }

  // The size of the picture in pixels follows the time a frame takes, so that a weak graphics chip keeps up.
  let share = 1, slow = 0, counted = 0;
  function fit(seconds) {
    counted++;
    slow += seconds;
    if (counted === 45) {
      if (slow / counted > 0.024 && share > 0.5) share *= 0.8;
      slow = counted = 0;
    }
    const dense = Math.min(devicePixelRatio, 2) * share;
    const wide = Math.round(canvas.clientWidth * dense), high = Math.round(canvas.clientHeight * dense);
    if (canvas.width !== wide || canvas.height !== high) Object.assign(canvas, { width: wide, height: high });
  }

  function frame(time) {
    const ease = value => value * value * (3 - 2 * value);
    // On a tall phone the angle is that of the width, or the room would be a slit.
    const high = canvas.height > canvas.width ? 2 * Math.atan(Math.tan(angle * Math.PI / 360) * canvas.height / canvas.width) : angle * Math.PI / 180;
    room.draw({ eye, turn, tilt, angle: high, time, lit: ease(lamps), plain: ease(plain) });
  }

  if (still) {
    fit(0);
    frame(still[8]);
    return;
  }
  let before = performance.now(), time = 0;
  if (document.pointerLockElement !== canvas) say(touch ? 'Left thumb walks, right thumb looks around.' : 'Click the room to look around. W A S D or the arrow keys walk, E is the light switch.');
  requestAnimationFrame(function next(now) {
    const seconds = Math.min((now - before) / 1000, 0.1);
    before = now;
    time += seconds;
    const toward = (value, goal) => goal > value ? Math.min(value + seconds / FADE, goal) : Math.max(value - seconds / FADE, goal);
    lamps = toward(lamps, state === 1 ? 1 : 0);
    plain = toward(plain, state === 0 ? 0 : 1);
    walk(seconds);
    fit(seconds);
    box.classList.toggle('walk-aimed', aimed());
    frame(time);
    requestAnimationFrame(next);
  });
}
