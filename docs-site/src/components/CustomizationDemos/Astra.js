// A working browser copy of samples/Laniakea.Customization.Sample -- custom.
// Each function is the C# method or class named above it, with the same numbers.
import React from 'react';
import {LiveMenu, drawFooter} from './LiveMenu';
import {accents, alpha, mix, rect, rgb} from './painter';
import {card, closeButton, drawButton, drawSwitch, drawValue, glow, panel, rail} from './neon';
import {drawEquipment, drawStar} from './astraArt';
import background from '../../../../samples/Laniakea.Customization.Sample/Assets/astra-background.jpg';
import character from '../../../../samples/Laniakea.Customization.Sample/Assets/astra-character.png';
import portraitPicture from '../../../../samples/Laniakea.Customization.Sample/Assets/astra-portrait.jpg';

const file = (...names) => names.map((n) => `Astra/${n}.cs`);
const pages = [
  {name: 'Overview', icon: 'User', sources: file('AstraSettings', 'Controls/LoadoutOrbit', 'Controls/OperatorCard', 'Controls/AstraButton', 'AstraLayout', 'AstraSidebar', 'AstraScene')},
  {name: 'Loadout', icon: 'Shield', sources: file('Loadout', 'Controls/PresetSelector', 'Controls/LoadoutSlotSelector', 'Controls/AstraStepper', 'EquipmentArt')},
  {name: 'Appearance', icon: 'Palette', sources: file('Appearance', 'AstraTheme', 'Controls/AccentPicker', 'Controls/ArtworkPicker', 'Controls/AstraSlider', 'Controls/AstraToggle', 'Controls/AppearancePreview')},
];

// Loadout.cs
const slots = [
  {name: 'Primary', label: 'Primary tool', items: ['Pulse Rifle', 'Precision Rifle', 'Support Tool']},
  {name: 'Secondary', label: 'Secondary tool', items: ['Sidearm', 'Scanner', 'Repair Kit']},
  {name: 'Utility', label: 'Utility slot', items: ['Shield', 'Beacon', 'Med Kit']},
];
const presets = {
  Balanced: ['Pulse Rifle', 'Sidearm', 'Beacon'],
  Precision: ['Precision Rifle', 'Sidearm', 'Shield'],
  Support: ['Support Tool', 'Scanner', 'Med Kit'],
};
const presetOf = (items) => Object.keys(presets).find((name) => presets[name].every((item, i) => item === items[i])) ?? 'Custom';

// AccentPicker.cs, Appearance.cs
const colours = [['Violet', '#9257ff'], ['Cyan', '#35c8f0'], ['Rose', '#ff5fa8'], ['Amber', '#ffb04a'], ['Mint', '#3fdda0']];
const artworks = ['Orbit', 'Nebula', 'Minimal'];
const defaultLook = {accent: '#9257ff', artwork: 'Orbit', opacity: 85, compact: false, motion: true};

const makeState = () => ({page: 'Overview', items: [...presets.Balanced], slot: 0, look: {...defaultLook}, saved: 'Not saved', resetPage: null});

const pictures = {background, character, portrait: portraitPicture};
const text = {family: "'Laniakea Inter', sans-serif", weight: 400};
const fonts = {
  title: {family: "'Segoe UI', 'Laniakea Inter', sans-serif", weight: 'italic 700', size: 34},
  body: {...text, size: 16},
  caption: {...text, weight: 500, size: 13},
};

// AstraTheme.For
function themeFor(look) {
  const colour = accents(rgb(look.accent));
  return {
    base: rgb('#0b0520'), shade: [rgb('#0b0420', look.opacity / 100), rgb('#0f0628', look.opacity / 100), rgb('#08031a', look.opacity / 100)],
    surface: rgb('#120a2c', 0.91), surface2: rgb('#1a1038'), surface3: rgb('#2c1b5c'), ink: rgb('#f6f0ff'), ink2: rgb('#bfb0e2'), ink3: rgb('#8e7fb8'),
    line: alpha(colour.accent, 0.38), line2: rgb('#a98bff', 0.28), highlight: alpha(colour.accent2, 0.55),
    rail: rgb('#a98bff', 0.22), hover: rgb('#a98bff', 0.1), danger: rgb('#ff7a8a'),
    ...colour,
    navHeight: look.compact ? 36 : 48, navGap: look.compact ? 4 : 10, still: !look.motion,
  };
}

// AstraScene.cs
function drawScene(ui, t, r, artwork, radius) {
  const {p} = ui;
  p.fill(r, t.base, radius);
  if (artwork === 'Minimal') return;
  p.image(r, ui.pictures.background, radius);
  p.fill(r, alpha(t.accent, 0.07), radius);
  const x = r.x + Math.min(r.w * 0.5, r.h * 0.385);
  p.clip(r, () => {
    if (artwork === 'Orbit') {
      const y = r.y + r.h * 0.24;
      for (let ring = 1; ring <= 3; ring++) {
        const size = r.h * (0.12 + 0.08 * ring);
        p.circle(x, y, size, alpha(t.accent2, 0.5 - ring * 0.11), 1.4);
        p.disc(x + Math.cos(ring * 2.1) * size, y + Math.sin(ring * 2.1) * size, r.h * 0.006, t.accent2);
      }
      p.stand(x, r.bottom, r.h, ui.pictures.character);
    } else {
      const y = r.y + r.h * 0.45;
      for (let layer = 24; layer >= 1; layer--) {
        const [w, h] = [r.h * 0.014 * layer, r.h * 0.018 * layer];
        p.disc(x, y, w, alpha(t.accent, 0.02), h);
        p.disc(x + r.h * 0.08, y - r.h * 0.14, w * 0.6, alpha(t.accent2, 0.016), h * 0.6);
      }
    }
  }, radius);
}

function drawPortrait(ui, t, x, y, radius) {
  const {p} = ui;
  const box = rect(x - radius, y - radius, radius * 2, radius * 2);
  glow(p, box, t.accent, radius, 0.9);
  p.disc(x, y, radius, t.surface3);
  p.image(box, ui.pictures.portrait, radius);
  p.circle(x, y, radius, t.accent2, 1.6);
}

// AstraSidebar.cs
function drawLight(p, t, row, edge) {
  panel(p, t, row, 9, 1);
  const bar = rect(edge + 5, row.y - 2, 4, row.h + 4);
  glow(p, bar, t.accent, 2, 1.4);
  p.fill(bar, t.accent2, 2);
}

function drawSidebar(ui, t, area) {
  const {p, state} = ui;
  p.shade(area, t.shade, 16, area.w * 0.4);
  const [x, y] = [44, 66];
  for (let layer = 4; layer >= 1; layer--) drawStar(p, x, y, 22 + layer * 4, alpha(t.accent, 0.12));
  drawStar(p, x, y, 24, t.accent);
  drawStar(p, x, y, 13, t.ink);
  drawStar(p, x + 22, y - 26, 8, t.ink);
  p.text('title', rect(x + 32, y - 28, 160, 40), 'ASTRA', t.ink);
  p.text('caption', rect(x + 34, y + 12, 160, 18), 'CUSTOM UI', t.accent2);

  const [top, step] = [150, t.navHeight + t.navGap];
  const slide = ui.toward('nav', pages.findIndex((page) => page.name === state.page), t.still);
  drawLight(p, t, rect(18, top + slide * step, 184, t.navHeight), 0);
  pages.forEach((page, i) => {
    const row = rect(18, top + i * step, 184, t.navHeight);
    const {clicked, hovered} = ui.button(row, page.name, page.name, {pressed: state.page === page.name});
    if (clicked) state.page = page.name;
    const lit = state.page === page.name || hovered;
    p.icon(page.icon, row.x + 18, row.cy - 11, 22, lit ? t.ink : t.accent2);
    p.text('body', rect(row.x + 56, row.y, 128, row.h), page.name, lit ? t.ink : t.ink2);
  });
  p.text('caption', rect(26, 672, 40, 24), '///', t.accent);
  p.text('caption', rect(50, 672, 150, 24), 'Demo 1.0', t.ink2);
}

// AstraLayout.cs
const headers = {
  Overview: ['Operator overview', 'Who you are and what you carry.'],
  Loadout: ['Loadout', 'Pick a preset or fill the slots yourself.'],
  Appearance: ['Appearance', 'Make the menu your own.'],
};

function drawWindow(ui, t, window) {
  const {p, state} = ui;
  drawScene(ui, t, window, state.look.artwork, 16);
  drawSidebar(ui, t, rect(0, 0, 220, window.h));

  const header = rect(426, 18, 749, 78);
  panel(p, t, header, 12);
  const page = pages.find(({name}) => name === state.page);
  const [title, subtitle] = headers[page.name];
  p.icon(page.icon, header.x + 20, header.cy - 17, 34, t.accent2);
  p.textAt(header.x + 72, header.y + 15, title, t.ink, 25);
  p.text('caption', rect(header.x + 72, header.y + 45, 300, 20), subtitle, t.ink2);
  const face = header.right - 160;
  drawPortrait(ui, t, face, header.cy, 27);
  p.text('body', rect(face + 42, header.y + 17, 120, 22), 'Operator', t.ink);
  p.text('caption', rect(face + 42, header.y + 40, 120, 20), 'Offline demo', t.accent2);
  closeButton(ui, t, rect(1186, 18, 36, 36));
  panel(p, t, rect(416, 667, 430, 43), 12);
}

// A section of an attribute page around a control `height` high; returns the place for the control.
function section(p, t, column, icon, title, height) {
  const [x, w] = column ? [850, 372] : [426, 410];
  card(p, t, rect(x, 110, w, height + 84), icon, title);
  return rect(x + 18, 168, w - 36, height);
}

// LoadoutOrbit.cs, OperatorCard.cs
function drawOverview(ui, t) {
  const {p, state} = ui;
  const left = section(p, t, 0, 'Radar', 'Equipped', 462);
  const [x, y, orbit] = [left.cx, left.cy, left.w / 2 - 46];
  for (let layer = 12; layer >= 1; layer--) p.disc(x, y, orbit * 0.085 * layer, alpha(t.accent, 0.014));
  p.circle(x, y, orbit * 0.68, t.line2);
  p.circle(x, y, orbit, t.accentLine, 1.2);
  for (let i = 0; i < 72; i++) {
    const [dx, dy, big] = [Math.cos((i * Math.PI) / 36), Math.sin((i * Math.PI) / 36), i % 6 === 0];
    const [from, to] = [orbit + 12, orbit + (big ? 22 : 16)];
    p.line(x + dx * from, y + dy * from, x + dx * to, y + dy * to, big ? t.ink3 : t.line2);
  }
  drawPortrait(ui, t, x, y, orbit * 0.56);
  const moving = state.look.motion && !ui.calm;
  if (moving) ui.keepDrawing();
  const turn = moving ? ((ui.now % 90000) * Math.PI * 2) / 90000 : 0;
  state.items.forEach((item, i) => {
    const angle = turn - Math.PI / 2 + (i * Math.PI * 2) / 3;
    const [ix, iy] = [x + Math.cos(angle) * orbit, y + Math.sin(angle) * orbit];
    p.disc(ix, iy, 41, t.surface2);
    p.disc(ix, iy, 35, t.surface3);
    glow(p, rect(ix - 35, iy - 35, 70, 70), t.accent, 35, 0.8, 5);
    p.circle(ix, iy, 35, t.accent2, 1.4);
    drawEquipment(p, rect(ix - 25, iy - 16, 50, 32), item, t.ink, t.surface3);
  });

  const right = section(p, t, 1, 'User', 'Profile', 462);
  const [cx, cy] = [right.x, right.y + 34];
  p.textAt(cx - 2, cy, 'Operator', t.ink, 52);
  p.text('body', rect(cx, cy + 66, right.w, 24), 'Field Specialist', t.accent2);
  p.circle(cx + 5, cy + 106, 4, t.ink3, 1.4);
  p.text('caption', rect(cx + 18, cy + 96, 200, 20), 'Offline demo', t.ink2);
  [['Active preset', presetOf(state.items)], ['Last saved', state.saved]].forEach(([label, value], i) => {
    const fact = rect(cx, cy + 150 + i * 72, right.w, 62);
    p.line(fact.x, fact.y, fact.right, fact.y, t.line2);
    p.text('body', fact, label, t.ink2);
    p.textAt(fact.right, fact.cy - 12, value, t.ink, 22, 'right');
  });
  const button = rect(cx, cy + 318, right.w, 50);
  const {clicked, hovered} = ui.button(button, 'Reset appearance');
  drawButton(p, t, button, 'Reset appearance', t.accent, false, hovered);
  if (clicked) state.look = {...defaultLook};
}

// PresetSelector.cs, LoadoutSlotSelector.cs, AstraStepper.cs
function drawLoadout(ui, t) {
  const {p, state} = ui;
  const left = section(p, t, 0, 'Layers', 'Presets', 458);
  Object.keys(presets).forEach((name, i) => {
    const r = rect(left.x, left.y + i * 140, left.w, 130);
    const active = presetOf(state.items) === name;
    const {clicked, hovered} = ui.button(r, `preset.${name}`, `Preset ${name}`, {pressed: active});
    if (clicked) state.items = [...presets[name]];
    const on = ui.toward(`preset.${name}`, active ? 1 : 0, t.still);
    panel(p, t, r, 10, on, hovered);
    p.text('body', rect(r.x + 18, r.y + 14, 200, 22), name, on > 0.5 || hovered ? t.ink : t.ink2);
    const ink = on > 0.5 ? t.accent2 : t.ink3;
    drawEquipment(p, rect(r.x + 18, r.y + 52, 92, 48), presets[name][0], ink, t.surface2);
    drawEquipment(p, rect(r.x + 136, r.y + 57, 72, 40), presets[name][1], ink, t.surface2);
    drawEquipment(p, rect(r.x + 232, r.y + 57, 72, 40), presets[name][2], ink, t.surface2);
  });
  const line = rect(left.x, left.y + 420, left.w, 38);
  p.text('body', line, 'Active preset', t.ink);
  p.text('body', line, presetOf(state.items), t.accent2, 'right');

  const right = section(p, t, 1, 'Shield', 'Equipment', 458);
  slots.forEach((slot, i) => {
    const r = rect(right.x, right.y + i * 140, right.w, 130);
    const {clicked, hovered} = ui.button(r, `slot.${slot.name}`, `${slot.name}: ${state.items[i]}`, {pressed: state.slot === i});
    if (clicked) state.slot = i;
    const on = ui.toward(`slot.${i}`, state.slot === i ? 1 : 0, t.still);
    panel(p, t, r, 10, on, hovered);
    p.text('caption', rect(r.x + 20, r.y + 36, 150, 20), slot.name, on > 0.5 ? t.accent2 : t.ink2);
    p.textAt(r.x + 20, r.y + 60, state.items[i], on > 0.5 ? t.ink : t.ink2, 18);
    drawEquipment(p, rect(r.right - 136, r.y + 22, 120, r.h - 44), state.items[i], on > 0.5 ? t.ink : t.ink3, t.surface2);
  });

  const {label, items} = slots[state.slot];
  const row = rect(right.x, right.y + 420, right.w, 38);
  const box = rect(row.right - 196, row.y, 196, 38);
  p.text('body', row, label, t.ink);
  p.fill(box, t.surface2, 8);
  p.border(box, t.line2, 8);
  const index = items.indexOf(state.items[state.slot]);
  [-1, 1].forEach((way) => {
    const arrow = rect(way < 0 ? box.x : box.right - 34, box.y, 34, box.h);
    const {clicked, hovered} = ui.button(arrow, `step.${way}`, `${label}: ${way < 0 ? 'previous' : 'next'}`);
    const push = ui.toward(`step.${way}`, hovered ? 2 * way : 0, t.still);
    p.chevron(arrow.cx + push, arrow.cy, 10, way, hovered ? t.accent : t.ink2);
    if (clicked) state.items = state.items.map((item, i) => (i === state.slot ? items[(index + way + items.length) % items.length] : item));
  });
  p.text('body', rect(box.x, box.y, box.w, box.h - 5), state.items[state.slot], t.ink, 'center');
  items.forEach((_, i) => p.fill(rect(box.cx - 14 + i * 14 - 5, box.bottom - 6, 10, 2), i === index ? t.accent : t.rail));
}

// AstraToggle.cs
function drawToggle(ui, t, row, label, key) {
  const {p, state} = ui;
  p.text('body', row, label, t.ink);
  const hit = rect(row.right - 46, row.y, 46, row.h);
  const {clicked, hovered} = ui.button(hit, key, label, {pressed: state.look[key]});
  if (clicked) state.look = {...state.look, [key]: !state.look[key]};
  drawSwitch(p, t, hit, ui.toward(key, state.look[key] ? 1 : 0, t.still), hovered);
}

// AccentPicker.cs, ArtworkPicker.cs, AstraSlider.cs
function drawAppearance(ui, t) {
  const {p, state} = ui;
  const set = (change) => {
    state.look = {...state.look, ...change};
  };
  const left = section(p, t, 0, 'Palette', 'Look', 436);
  p.text('body', rect(left.x, left.y, 140, 38), 'Accent color', t.ink);
  colours.forEach(([name, hex], i) => {
    const area = rect(left.right - 196 + i * 39.2, left.y, 39.2, 38);
    const {clicked, hovered} = ui.button(area, name, `Accent color ${name}`, {tip: name, pressed: state.look.accent === hex});
    if (clicked) set({accent: hex});
    const on = ui.toward(name, state.look.accent === hex ? 1 : 0, t.still);
    const x = area.right - 16;
    p.disc(x, area.cy, 11 + 6 * on, rgb(hex, 0.28));
    p.disc(x, area.cy, 10, rgb(hex));
    p.circle(x, area.cy, 14, mix(hovered ? t.ink3 : t.line2, t.ink, on), 1.4);
  });

  p.text('body', rect(left.x, left.y + 48, 200, 34), 'Sidebar artwork', t.ink);
  const width = (left.w - 20) / 3;
  artworks.forEach((artwork, i) => {
    const tile = rect(left.x + i * (width + 10), left.y + 84, width, 208);
    const active = state.look.artwork === artwork;
    const {clicked, hovered} = ui.button(tile, artwork, `Sidebar artwork ${artwork}`, {pressed: active});
    if (clicked) set({artwork});
    const on = ui.toward(artwork, active ? 1 : 0, t.still);
    if (on > 0) glow(p, tile, t.accent, 9, on);
    drawScene(ui, t, tile, artwork, 9);
    p.border(tile, mix(hovered ? t.accentLine : t.line2, t.accent2, on), 9, 1.4);
    const name = rect(tile.x + 6, tile.bottom - 30, tile.w - 12, 24);
    p.fill(name, t.surface, 6);
    p.text('caption', name, artwork, active ? t.ink : t.ink2, 'center');
  });

  const row = rect(left.x, left.y + 302, left.w, 38);
  const track = rect(left.right - 196, row.y, 122, 38);
  p.text('body', row, 'Sidebar opacity', t.ink);
  const {value, hovered} = ui.slider(track, 'opacity', 'Sidebar opacity', state.look.opacity, 50, 100);
  if (value !== state.look.opacity) set({opacity: value});
  rail(p, t, track, (value - 50) / 50, hovered);
  drawValue(p, t, rect(left.right - 56, row.y, 56, 38), `${value}%`);
  drawToggle(ui, t, rect(left.x, left.y + 350, left.w, 38), 'Compact navigation', 'compact');
  drawToggle(ui, t, rect(left.x, left.y + 398, left.w, 38), 'Motion effects', 'motion');
  drawPreview(ui, t, section(p, t, 1, 'Eye', 'Preview', 462));
}

// AppearancePreview.cs
function drawPreview(ui, t, window) {
  const {p, state} = ui;
  drawScene(ui, t, window, state.look.artwork, 10);
  const side = rect(window.x, window.y, window.w * 0.4, window.h);
  p.shade(side, t.shade, 10, side.w * 0.4);
  drawStar(p, side.x + 28, side.y + 34, 13, t.accent2);
  p.fill(rect(side.x + 48, side.y + 30, 58, 8), t.ink, 4);

  if (!ui.calm) ui.keepDrawing();
  const selected = ui.calm ? 0 : Math.floor(ui.now / 1500) % 3;
  const step = t.navHeight + t.navGap;
  const row = rect(side.x + 16, side.y + 72, side.w - 26, t.navHeight);
  drawLight(p, t, rect(row.x, row.y + ui.toward('preview', selected, t.still) * step, row.w, row.h), side.x);
  for (let i = 0; i < 3; i++) p.fill(rect(row.x + 14, row.cy + i * step - 3, row.w * (0.66 - i * 0.1), 6), i === selected ? t.ink : t.ink2, 3);

  const page = rect(window.right - window.w * 0.3, window.y + 18, window.w * 0.3 - 14, window.h - 36);
  const height = (page.h - 20) / 3;
  for (let i = 0; i < 3; i++) panel(p, t, rect(page.x, page.y + i * (height + 10), page.w, height), 7, i ? 0 : 0.7);
  p.border(window, t.accentLine, 10);
}

const drawPage = {Overview: drawOverview, Loadout: drawLoadout, Appearance: drawAppearance};

function draw(ui) {
  const {state} = ui;
  const before = JSON.stringify([state.items, state.look]);
  const theme = themeFor(state.look);
  const window = rect(0, 0, 1240, 720);
  drawWindow(ui, theme, window);
  drawPage[state.page](ui, theme);
  drawFooter(ui, theme, 426, 836, 689, 'astra.json', () => {
    state.items = [...presets.Balanced];
    state.look = {...defaultLook};
  });
  ui.p.border(window, theme.accentLine, 16, 1.4);
  if (JSON.stringify([state.items, state.look]) !== before) state.saved = new Date().toTimeString().slice(0, 8);
}

export default function AstraDemo() {
  return <LiveMenu label="Astra, live copy" width={1240} height={720} {...{pages, makeState, draw, fonts, pictures}} />;
}
