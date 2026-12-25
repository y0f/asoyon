// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// The controls under the screen, put together from the sheet that AsoDemoWeb.cs drew with the real interface: the bar while it
// plays with every toggle on, paused with every toggle off and with nothing playing, and the digits of its numbers.

const ON = 0, OFF = 1, IDLE = 2, GLYPHS = 3;
// What a visitor can press, in the order of the bar.
const KEYS = ['previous', 'play', 'next', 'stop', 'repeat', 'shuffle', 'mute', 'volume', 'subtitles', 'lock'];

// layout: the panel of room.json. upload(pixels, x, y, wide, high) takes a part of the picture that changed, and the size of
// all of it.
export function panel(layout, upload) {
  const parts = Object.fromEntries(layout.parts.map(part => [part.name, part]));
  const fields = Object.fromEntries(layout.fields.map(field => [field.name, field]));
  const canvas = document.createElement('canvas');
  // The picture is read back after every change, which a canvas in memory does without waiting for the graphics chip.
  const pen = canvas.getContext('2d', { willReadFrequently: true });
  let sheet, wide, high, shown, look, clock, changed;

  const clocked = seconds => `${Math.floor(seconds / 60)}:${String(Math.floor(seconds % 60)).padStart(2, '0')}`;
  const level = state => state.muted ? 0 : Math.round(state.volume * 100);

  // Whole pixels around a place that is given as a share of the bar.
  function pixels({ x, y, w, h }) {
    const left = Math.floor(x * wide), top = Math.floor(y * high);
    return [left, top, Math.ceil((x + w) * wide) - left, Math.ceil((y + h) * high) - top];
  }

  function copy(row, x, y, w, h, to = x, from = x) {
    pen.clearRect(to, y, w, h);
    pen.drawImage(sheet, from, row * high + y, w, h, to, y, w, h);
    const [left, top, right, bottom] = changed ?? [to, y, to + w, y + h];
    changed = [Math.min(left, to), Math.min(top, y), Math.max(right, to + w), Math.max(bottom, y + h)];
  }

  const take = (name, row) => copy(row, ...pixels(parts[name]));

  function write(name, text) {
    const field = fields[name];
    const [x, y, w, h] = pixels(field);
    copy(GLYPHS, x, y, w, h, x, Math.round(field.at * wide));
    const glyphs = [...text].map(glyph => layout.glyphs.indexOf(glyph));
    let at = field.anchor - field.align * glyphs.reduce((sum, glyph) => sum + field.step[glyph], 0);
    // The cells are a little wider than their glyphs. Only the lighter pixel counts, so none wipes out its neighbour.
    pen.globalCompositeOperation = 'lighten';
    for (const glyph of glyphs) {
      pen.drawImage(sheet, Math.round(field.cellAt[glyph] * wide), GLYPHS * high + y, Math.round(field.cellWide[glyph] * wide), h,
        Math.round((at - field.lead[glyph]) * wide), y, Math.round(field.cellWide[glyph] * wide), h);
      at += field.step[glyph];
    }
    pen.globalCompositeOperation = 'source-over';
  }

  // A slider at a share of its way: the full bar up to the knob, the empty bar after it, and the knob of the empty one.
  function slide(name, share) {
    const knob = parts[name + 'Knob'], end = parts[name + 'End'];
    const [x, y, w, h] = pixels(knob);
    const left = Math.min(x, Math.floor(parts[name].x * wide)), right = Math.ceil((end.x + end.w) * wide);
    const at = x + Math.round((end.x - knob.x) * wide * share), middle = at + (w >> 1);
    copy(ON, left, y, middle - left, h);
    copy(OFF, middle, y, right - middle, h);
    copy(OFF, x, y, w, h, at);
  }

  function times(state) {
    if (state.idle) return;
    write('elapsed', clocked(state.seconds));
    write('duration', clocked(layout.seconds));
    slide('seek', state.seconds / layout.seconds);
  }

  // state: playing, idle, repeat, shuffle, subtitles, locked and muted as true or false, volume from 0 to 1 and the seconds played.
  function show(state) {
    shown = state;
    if (!sheet) return;
    const loud = level(state);
    const now = JSON.stringify([state.idle, state.playing, state.repeat, state.shuffle, state.subtitles, state.locked, loud]);
    const second = state.idle ? '' : `${Math.floor(state.seconds)} ${Math.round(state.seconds / layout.seconds * wide)}`;
    if (now !== look) {
      const playing = state.playing ? ON : OFF;
      copy(state.idle ? IDLE : ON, 0, 0, wide, high);
      if (!state.idle) for (const name of ['play', 'status']) take(name, playing);
      if (!state.idle) take('subtitles', state.subtitles ? ON : OFF);
      take('repeat', state.repeat ? ON : OFF);
      take('shuffle', state.shuffle ? ON : OFF);
      take('lock', state.locked ? ON : OFF);
      // The speaker on the key says how loud it is: crossed out, quiet or loud, as the three pictures have it.
      take('mute', loud === 0 ? OFF : loud < 35 ? IDLE : ON);
      write('level', String(loud));
      slide('volume', loud / 100);
      times(state);
    } else if (second !== clock) times(state);
    look = now;
    clock = second;
    if (!changed) return;
    const [left, top, right, bottom] = changed;
    changed = null;
    upload(pen.getImageData(left, top, right - left, bottom - top), left, top, wide, high);
  }

  return {
    show,
    // A sheet at another size takes the place of the one before.
    use(image) {
      sheet = image;
      wide = canvas.width = image.width;
      high = canvas.height = image.height / 4;
      look = null;
      if (shown) show(shown);
    },
    // The key at a place on the bar, as shares of its width and its height from the upper left corner, and where on the key.
    at(x, y) {
      const name = KEYS.find(key => x >= parts[key].x && x <= parts[key].x + parts[key].w && y >= parts[key].y && y <= parts[key].y + parts[key].h);
      if (!name || shown.idle && (name === 'stop' || name === 'subtitles')) return null;
      const knob = parts.volumeKnob, end = parts.volumeEnd;
      return { name, part: parts[name], share: Math.max(0, Math.min(1, (x - knob.x - knob.w / 2) / (end.x - knob.x))) };
    },
  };
}
