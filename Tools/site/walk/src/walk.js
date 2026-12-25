// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// The walk through the demo room: the page around the picture, the keys, the mouse and the thumbs, where a visitor may stand
// and what they can use.

import { load } from './room.js';

const EYE = 1.6, BODY = 0.25, WALK = 2, RUN = 4, FADE = 1.8;
// A jump and a fall as in VRChat.
const JUMP = 3, GRAVITY = 9.8;
// How far an arm reaches for the controls, how long a tap shows what it used, and how long the screen takes to go dark.
const REACH = 3, SHOWN = 0.8, CUT = 0.4;
const VOLUME = 0.64;
// What the switch says it does next, as in the room: black light, lit, dark.
const NEXT = ['Lights on', 'Lights off', 'Black light'];
const NAMES = { previous: 'Previous', next: 'Next', stop: 'Stop', repeat: 'Repeat', shuffle: 'Shuffle', subtitles: 'Subtitles', volume: 'Volume' };

const box = document.querySelector('.walk');
const canvas = box.querySelector('canvas');
const start = box.querySelector('.walk-start');
const note = box.querySelector('.walk-note');
const hint = box.querySelector('.walk-hint');
const tip = box.querySelector('.walk-tip');
const lamp = box.querySelector('.walk-light');
const hop = box.querySelector('.walk-jump');
const full = document.querySelector('.walk-full');
const sound = document.querySelector('.walk-sound');
const music = Object.assign(new Audio(), { loop: true, volume: 0.25, preload: 'none' });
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
  box.querySelector('.walk-size').hidden = false;
  start.addEventListener('click', begin);
  // The page counts as loaded once the still is drawn, which is when a headless browser takes its picture.
  if (still) {
    document.body.classList.add('walk-still');
    await begin();
  }
}

// The seconds between two pictures of this screen, measured while the room loads. A busy moment only makes a gap longer, so
// one of the shorter gaps of twenty is the screen itself.
function paced() {
  return new Promise(done => {
    const gaps = [];
    let before;
    requestAnimationFrame(function next(now) {
      if (before !== undefined) gaps.push(now - before);
      before = now;
      if (gaps.length < 20) requestAnimationFrame(next);
      else done(gaps.sort((a, b) => a - b)[5] / 1000);
    });
  });
}

async function begin() {
  start.disabled = true;
  // A browser lets sound start only from the click itself, so not after the room has loaded.
  if (!still) {
    music.src = new URL('walk/dreamland.mp3', location.href).href;
    if (localStorage.getItem('walk-sound') !== 'off') music.play().catch(() => {});
  }
  start.textContent = 'Loading the room';
  let room, pace;
  try {
    [room, pace] = await Promise.all([load(gl, new URL('walk/', location.href).href, touch), still ? 0 : paced()]);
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
    canvas.focus();
    // The click on the start button still counts when the room loaded quickly. Otherwise a click on the room catches the mouse.
    if (!touch) catchMouse();
  }
  run(room, pace);
}

// Refused within a second of Escape, and then the next click asks again.
function catchMouse() {
  Promise.resolve(canvas.requestPointerLock()).catch(() => {});
}

function run(room, pace) {
  const { manifest, controls } = room;
  const eye = [manifest.spawn.x, EYE, manifest.spawn.z];
  let turn = manifest.spawnTurn * Math.PI / 180, tilt = 0, angle = 70;
  let state = 0, lamps = 0, plain = 0;
  const speed = [0, 0], keys = new Set(), stick = { id: null, x: 0, y: 0 }, look = { id: null };
  // The feet over the floor and how fast they rise, and how far the knees give after a landing.
  let feet = 0, rise = 0, standing = true, leap = false, dip = 0, dipping = 0;
  // The player is a dummy that shows the trip: its number, the seconds it has played and how bright the screen is.
  const player = { playing: true, idle: false, repeat: true, shuffle: false, subtitles: true, locked: false, muted: false, volume: VOLUME, seconds: 0 };
  let trip = 0, wanted = 0, played = 0, bright = 1;

  if (still) {
    const [x, y, z, atX, atY, atZ, wide, light, seconds] = still;
    eye.splice(0, 3, x, y, z);
    turn = Math.atan2(atX - x, atZ - z);
    tilt = Math.atan2(atY - y, Math.hypot(atX - x, atZ - z));
    angle = wide;
    state = light;
    lamps = state === 1 ? 1 : 0;
    plain = state === 0 ? 0 : 1;
    played = seconds;
  }

  function light() {
    state = (state + 1) % 3;
    lamp.textContent = NEXT[state];
  }

  function press({ name, share }) {
    if (name === 'play') {
      if (player.idle) played = 0;
      player.playing = player.idle || !player.playing;
      player.idle = false;
    } else if (name === 'stop') {
      player.idle = true;
      player.playing = false;
    } else if (name === 'previous' || name === 'next') {
      wanted += name === 'next' ? 1 : -1;
      player.playing = true;
      player.idle = false;
    } else if (name === 'lock') player.locked = !player.locked;
    else if (name === 'volume') {
      player.volume = share;
      player.muted = false;
    } else if (name !== 'mute') player[name] = !player[name];
    else if (player.muted || !player.volume) {
      // As the real key: a slider at nothing goes back to where it was.
      player.muted = false;
      player.volume ||= VOLUME;
    } else player.muted = true;
  }

  const forward = () => [Math.sin(turn) * Math.cos(tilt), Math.sin(tilt), Math.cos(turn) * Math.cos(tilt)];
  // On a tall phone the angle is that of the width, or the room would be a slit.
  const high = () => canvas.height > canvas.width ? 2 * Math.atan(Math.tan(angle * Math.PI / 360) * canvas.height / canvas.width) : angle * Math.PI / 180;

  // What a look along a ray meets within reach: its name, the box that gets the outline and what using it does.
  function aim(ray) {
    const dot = (a, b) => a.x * b.x + a.y * b.y + a.z * b.z;
    const from = { x: eye[0], y: eye[1], z: eye[2] }, along = { x: ray[0], y: ray[1], z: ray[2] };
    const to = (point, scale = 1) => ({ x: (point.x - from.x) * scale, y: (point.y - from.y) * scale, z: (point.z - from.z) * scale });
    // The switch is a ball on the wall beside the door, twice as large here so that it is easy to meet.
    const lever = to(manifest.lightSwitch), near = dot(lever, along), plate = manifest.lightSwitchPlate;
    if (near > 0 && near < manifest.lightSwitchReach && dot(lever, lever) - near * near < (2 * manifest.lightSwitchRadius) ** 2) {
      const center = { ...manifest.lightSwitch, z: manifest.lightSwitch.z + 0.012 };
      return { says: NEXT[state], use: light, glow: { center, right: { x: plate.x / 2, y: 0, z: 0 }, up: { x: 0, y: plate.y / 2, z: 0 }, round: 0.013 } };
    }
    const { center, right, up } = manifest.controls;
    const front = { x: right.y * up.z - right.z * up.y, y: right.z * up.x - right.x * up.z, z: right.x * up.y - right.y * up.x };
    const far = dot(to(center), front) / dot(along, front);
    if (!(far > 0 && far <= REACH)) return null;
    const met = to(center, -1);
    for (const axis of ['x', 'y', 'z']) met[axis] += along[axis] * far;
    const key = controls.at(dot(met, right) / dot(right, right) / 2 + 0.5, 0.5 - dot(met, up) / dot(up, up) / 2);
    if (!key) return null;
    const { x, y, w, h } = key.part, aside = 2 * x + w - 1, above = 1 - 2 * y - h;
    // A little before the bar, so that the line is not lost in it.
    const middle = { x: center.x + right.x * aside + up.x * above - along.x * 0.004, y: center.y + right.y * aside + up.y * above - along.y * 0.004, z: center.z + right.z * aside + up.z * above - along.z * 0.004 };
    const half = (vector, by) => ({ x: vector.x * by, y: vector.y * by, z: vector.z * by });
    const says = key.name === 'play' ? player.playing ? 'Pause' : 'Play' : key.name === 'lock' ? player.locked ? 'Unlock' : 'Lock'
      : key.name === 'mute' ? player.muted || !player.volume ? 'Unmute' : 'Mute' : NAMES[key.name];
    return { says, use: () => press(key), glow: { center: middle, right: half(right, w), up: half(up, h), round: 0.25 * Math.min(Math.hypot(right.x, right.y, right.z) * w, Math.hypot(up.x, up.y, up.z) * h) } };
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

  // With a mouse it is what the middle of the picture meets. A finger taps on it, and the outline stays for a moment.
  let met = null, tapped = 0;
  canvas.addEventListener('click', event => {
    if (touch || event.pointerType === 'touch') return;
    if (document.pointerLockElement !== canvas) catchMouse();
    else met?.use();
  });
  document.addEventListener('pointerlockchange', () => {
    const locked = document.pointerLockElement === canvas;
    box.classList.toggle('walk-locked', locked);
    say(locked ? 'W A S D or the arrow keys walk, Shift is faster, Space jumps. A click or E uses what the dot is on. Esc frees the mouse.' : 'Click the room to look around again.');
  });
  document.addEventListener('mousemove', event => {
    if (document.pointerLockElement === canvas) turnBy(event.movementX, event.movementY, 0.0022);
  });
  // The keys walk wherever the page is, except on a link or a button of its own, where they belong to that.
  const walking = () => [canvas, document.body, null].includes(document.activeElement);
  document.addEventListener('keydown', event => {
    if (!walking() || event.ctrlKey || event.altKey || event.metaKey) return;
    if (event.code === 'KeyE') {
      if (!event.repeat) met?.use();
    } else if (event.code === 'Space') leap = !event.repeat;
    else if (/^(Key[WASD]|Arrow|Shift)/.test(event.code)) keys.add(event.code);
    else return;
    event.preventDefault();
  });
  document.addEventListener('keyup', event => keys.delete(event.code));
  window.addEventListener('blur', () => keys.clear());
  // A button pressed with the mouse or a finger gives the keys back to the room. Pressed with a key, it keeps them.
  const back = event => event.detail && canvas.focus();
  lamp.addEventListener('click', event => {
    light();
    back(event);
  });
  lamp.textContent = NEXT[state];
  hop.hidden = !touch;
  hop.addEventListener('pointerdown', () => leap = true);

  // The left half of the picture is a stick that moves, the right half turns the head. A mouse that the browser does not
  // let the page catch turns the head while its button is held.
  canvas.addEventListener('pointerdown', event => {
    if (event.pointerType !== 'touch' && document.pointerLockElement === canvas) return;
    const half = event.pointerType === 'touch' && event.offsetX < canvas.clientWidth / 2 ? stick : look;
    if (half.id !== null) return;
    Object.assign(half, { id: event.pointerId, fromX: event.clientX, fromY: event.clientY, x: 0, y: 0, still: event.pointerType === 'touch' });
    canvas.setPointerCapture(event.pointerId);
  });
  canvas.addEventListener('pointermove', event => {
    const half = [stick, look].find(held => held.id === event.pointerId);
    if (!half) return;
    if (Math.hypot(event.clientX - half.fromX, event.clientY - half.fromY) > 8) half.still = false;
    if (half === stick) {
      stick.x = Math.max(-1, Math.min(1, (event.clientX - stick.fromX) / 50));
      stick.y = Math.max(-1, Math.min(1, (stick.fromY - event.clientY) / 50));
    } else {
      turnBy(event.clientX - look.fromX, event.clientY - look.fromY, 0.005);
      Object.assign(look, { fromX: event.clientX, fromY: event.clientY });
    }
  });
  for (const type of ['pointerup', 'pointercancel']) {
    canvas.addEventListener(type, event => {
      for (const half of [stick, look]) {
        if (event.pointerId !== half.id) continue;
        // A finger that came down and went up in one place tapped on what is under it.
        if (half.still && type === 'pointerup') {
          const tall = Math.tan(high() / 2), aside = (2 * event.offsetX / canvas.clientWidth - 1) * tall * canvas.width / canvas.height, above = (1 - 2 * event.offsetY / canvas.clientHeight) * tall;
          const ahead = forward(), ray = [ahead[0] + Math.cos(turn) * aside - Math.sin(turn) * Math.sin(tilt) * above, ahead[1] + Math.cos(tilt) * above, ahead[2] - Math.sin(turn) * aside - Math.cos(turn) * Math.sin(tilt) * above];
          const long = Math.hypot(...ray);
          met = aim(ray.map(part => part / long));
          tapped = SHOWN;
          met?.use();
        }
        Object.assign(half, { id: null, x: 0, y: 0 });
      }
    });
  }

  sound.hidden = false;
  const said = () => sound.textContent = music.paused ? 'Sound on' : 'Sound off';
  music.addEventListener('play', said);
  music.addEventListener('pause', said);
  said();
  sound.addEventListener('click', event => {
    localStorage.setItem('walk-sound', music.paused ? 'on' : 'off');
    if (music.paused) music.play().catch(() => {});
    else music.pause();
    back(event);
  });
  document.addEventListener('visibilitychange', () => {
    if (document.hidden) music.pause();
    else if (localStorage.getItem('walk-sound') !== 'off') music.play().catch(() => {});
  });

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
    // Out of each thing that is higher than the feet by the shorter way, then back between the walls. The top of a lower
    // thing is ground to stand on.
    let ground = 0;
    for (const { center, size } of manifest.boxes) {
      const x = eye[0] - center.x, z = eye[2] - center.z, deepX = size.x / 2 + BODY - Math.abs(x), deepZ = size.z / 2 + BODY - Math.abs(z);
      if (deepX <= 0 || deepZ <= 0) continue;
      const top = center.y + size.y / 2;
      if (top <= feet + 0.02) ground = Math.max(ground, top);
      else if (deepX < deepZ) eye[0] += Math.sign(x) * deepX;
      else eye[2] += Math.sign(z) * deepZ;
    }
    eye[0] = Math.max(manifest.floorMin.x + BODY, Math.min(manifest.floorMax.x - BODY, eye[0]));
    eye[2] = Math.max(manifest.floorMin.z + BODY, Math.min(manifest.floorMax.z - BODY, eye[2]));

    if (leap && standing) rise = JUMP;
    leap = false;
    rise -= GRAVITY * seconds;
    feet += rise * seconds;
    if (feet <= ground) {
      // The knees take what is left of the fall.
      if (!standing) dipping = -0.6 * rise;
      feet = ground;
      rise = 0;
    }
    standing = feet === ground;
    // A spring that comes to rest without swinging, in steps short enough for it.
    const step = Math.min(seconds, 0.03);
    dipping -= (180 * dip + 27 * dipping) * step;
    dip += dipping * step;
    eye[1] = EYE + feet - dip;
  }

  // The size of the picture in pixels follows the time a frame takes, so that a weak graphics chip keeps up: judged on the
  // middle one of the frames of a second and a half once every picture has arrived, never below three quarters of the
  // pixels of the screen or one pixel of the page, and back up when the frames come as fast as the screen shows them. Each
  // time that was too much, the next try waits twice as long.
  const dense = Math.min(devicePixelRatio, 2), least = Math.min(1, Math.max(1 / dense, 0.75));
  let share = 1, gaps = [], counted = 0, calm = 0, patience = 4, settled = false;
  room.sharpened.catch(console.error).then(() => settled = true);
  function fit(seconds) {
    if (settled) {
      gaps.push(seconds);
      counted += seconds;
    }
    if (counted >= 1.5) {
      const middle = gaps.sort((a, b) => a - b)[gaps.length >> 1];
      if (middle > pace * 1.5 && share > least) {
        share = Math.max(least, share * 0.85);
        patience = Math.min(patience * 2, 64);
        calm = 0;
      } else if (middle < pace * 1.2 && share < 1 && (calm += counted) >= patience) {
        share = Math.min(1, share / 0.85);
        calm = 0;
      }
      gaps = [];
      counted = 0;
    }
    const wide = Math.round(canvas.clientWidth * dense * share), tall = Math.round(canvas.clientHeight * dense * share);
    if (canvas.width !== wide || canvas.height !== tall) Object.assign(canvas, { width: wide, height: tall });
  }

  function frame(time) {
    const ease = value => value * value * (3 - 2 * value);
    player.seconds = played % manifest.panel.seconds;
    controls.show(player);
    room.draw({ eye, turn, tilt, angle: high(), time, lit: ease(lamps), plain: ease(plain), film: [played, trip, ease(bright)], glow: met?.glow });
  }

  if (still) {
    fit(0);
    frame(still[8]);
    return;
  }
  let before = performance.now(), time = 0, told = '';
  if (document.pointerLockElement !== canvas) say(touch ? 'Left thumb walks, right thumb looks around. Tap what you want to use.' : 'Click the room to look around. W A S D or the arrow keys walk, Space jumps, E uses what the dot is on.');
  requestAnimationFrame(function next(now) {
    const gap = (now - before) / 1000, seconds = Math.min(gap, 0.1);
    before = now;
    time += seconds;
    const toward = (value, goal, within) => goal > value ? Math.min(value + seconds / within, goal) : Math.max(value - seconds / within, goal);
    lamps = toward(lamps, state === 1 ? 1 : 0, FADE);
    plain = toward(plain, state === 0 ? 0 : 1, FADE);
    // Another trip starts while the screen is dark.
    bright = toward(bright, player.idle || trip !== wanted ? 0 : 1, CUT);
    if (!bright && trip !== wanted) {
      trip = wanted;
      played = 0;
    }
    if (player.playing) played += seconds;
    walk(seconds);
    fit(gap);
    if (!touch) met = aim(forward());
    else if ((tapped -= seconds) <= 0) met = null;
    const says = met?.says ?? '';
    if (says !== told) tip.textContent = told = says;
    frame(time);
    requestAnimationFrame(next);
  });
}
