// A working browser copy of samples/Laniakea.Customization.Sample -- complex.
// Each function is the C# class named above it, with the same numbers.
import React from 'react';
import {LiveMenu, drawFooter} from './LiveMenu';
import {accents, alpha, rect, rgb} from './painter';
import {card, closeButton, drawButton, drawSwitch, drawValue, glow, panel, rail} from './neon';
import {compass, frame, keycap, pickupSign, rose, scene, stamina} from './wayfinderArt';
import {activeProfile, categories, defaults, features, firstRows, helpFor, profiles, samplePickup, sections} from './wayfinderData';
import background from '../../../../samples/Laniakea.Customization.Sample/Assets/wayfinder-background.jpg';
import character from '../../../../samples/Laniakea.Customization.Sample/Assets/wayfinder-character.png';
import view from '../../../../samples/Laniakea.Customization.Sample/Assets/wayfinder-view.jpg';

const file = (...names) => names.map((n) => `Wayfinder/${n}.cs`);
const pages = [
  {name: 'Overview', icon: 'Globe', sources: file('OverviewPage', 'WayfinderLayout', 'WayfinderLayout.Widgets', 'WayfinderSidebar', 'WayfinderMenu')},
  {name: 'Gameplay', icon: 'Bolt', sources: [...file('GameplaySettings', 'Controls/WayfinderToggle', 'Controls/WayfinderSlider', 'Controls/LivePreview', 'KeptSettings'), 'Neon.cs']},
  {name: 'World & HUD', icon: 'Eye', sources: file('WorldSettings', 'Controls/HudPreview', 'HudView', 'HudPanels')},
  {name: 'Controls', icon: 'Sliders', sources: file('ControlSettings', 'Controls/Keycap', 'Controls/KeyMap')},
  {name: 'Activity Log', icon: 'Layers', sources: file('ActivityLogPage', 'ActivityLog', 'CategoryChart')},
  {name: 'Profiles', icon: 'User', sources: file('ProfilesPage', 'Profile', 'WayfinderTheme', 'WayfinderShapes')},
  {name: 'About', icon: 'Picture', sources: file('AboutPage')},
];

const WIDTH = 1280;
const TOP = 124; // the two panels are above the window here; in the sample they are anywhere on the screen
const LEFT = 248; // where the page starts
const PAGE = TOP + 82;
const HEIGHT = TOP + 740;

const makeState = () => ({page: 'Overview', v: {...defaults}, kept: {...defaults}, rows: firstRows, find: '', capturing: null, resetPage: null});

const pictures = {background, character, view};
const text = {family: "'Laniakea Inter', sans-serif", weight: 400};
const fonts = {
  title: {family: "'Segoe UI', 'Laniakea Inter', sans-serif", weight: 'italic 700', size: 30},
  body: {...text, size: 15},
  caption: {...text, weight: 500, size: 13},
};

// WayfinderTheme.cs
const normal = {
  base: rgb('#040b1a'), shade: [rgb('#040c1e', 0.62), rgb('#040c1e', 0.5), rgb('#030916', 0.3)],
  surface: rgb('#08162e', 0.88), surface2: rgb('#0c1e3c'), surface3: rgb('#17345f'),
  ink: rgb('#f0f9ff'), ink2: rgb('#b0cae6'), ink3: rgb('#7f9cc2'), mint: rgb('#5fe0b0'), danger: rgb('#ff6f7d'),
  line: rgb('#4fc8ff', 0.34), line2: rgb('#7fc8ff', 0.28), highlight: rgb('#a8eaff', 0.55), rail: rgb('#7fc8ff', 0.2), hover: rgb('#7fc8ff', 0.09),
  ...accents(rgb('#2fc4f8')),
};
const black = rgb('#000000');
const contrast = {
  ...normal,
  base: black, shade: [black, black, black], surface: black, surface2: black, surface3: rgb('#1e1e1e'),
  ink: rgb('#ffffff'), ink2: rgb('#f0f0f0'), ink3: rgb('#d0d0d0'),
  line: rgb('#ffffff', 0.6), line2: rgb('#ffffff', 0.6), highlight: rgb('#ffffff', 0.8), rail: rgb('#ffffff', 0.35),
};

const set = (ui, change) => {
  ui.state.v = {...ui.state.v, ...change};
};

const open = (state, page) => Object.assign(state, {page, find: '', capturing: null});

// WayfinderSidebar.cs
function drawSidebar(ui, t) {
  const {p, state} = ui;
  p.shade(rect(0, TOP, 170, 740), t.shade, 16, 66);
  rose(p, t, 40, TOP + 62, 27, 0);
  p.text('title', rect(70, TOP + 36, 160, 36), 'WAYFINDER', t.ink);
  p.text('caption', rect(73, TOP + 72, 160, 18), 'COMPLEX UI', t.accent);

  const row = (i) => rect(16, TOP + 132 + i * 48, 204, 42);
  const selected = pages.findIndex((page) => page.name === state.page);
  panel(p, t, row(ui.toward('nav', selected, state.v.reduceMotion)), 14, 1);
  pages.forEach((page, i) => {
    const r = row(i);
    const {clicked, hovered} = ui.button(r, page.name, page.name, {pressed: i === selected});
    if (clicked) open(state, page.name);
    const ink = i === selected || hovered ? t.ink : t.ink2;
    p.icon(page.icon, r.x + 16, r.cy - 10, 20, i === selected ? t.accent2 : ink);
    p.text('body', rect(r.x + 50, r.y, 150, r.h), page.name, ink);
  });
  p.text('caption', rect(24, TOP + 694, 40, 24), '///', t.accent);
  p.text('caption', rect(48, TOP + 694, 150, 24), 'Offline demo', t.ink2);
}

// WayfinderLayout.cs
function drawWindow(ui, t) {
  const {p, state} = ui;
  const window = rect(0, TOP, WIDTH, 740);
  p.fill(window, t.base, 16);
  if (!state.v.highContrast) {
    p.image(window, ui.pictures.background, 16);
    p.stand(142, window.bottom - 22, 256, ui.pictures.character);
  }
  drawSidebar(ui, t);

  const tabs = rect(LEFT, TOP + 14, 1006, 56);
  panel(p, t, tabs, 12);
  closeButton(ui, t, rect(tabs.right - 45, tabs.y + 11, 34, 34));
  const field = rect(tabs.right - 231, tabs.y + 11, 176, 34);
  p.fill(field, t.surface2, 8);
  p.border(field, t.line2, 8);
  p.icon('Search', field.x + 11, field.cy - 7, 14, t.ink2);
  state.find = ui.search(field, 'find', 'Jump to...', state.find);
  drawTabs(ui, t, rect(tabs.x, tabs.y, field.x - 8 - tabs.x, tabs.h));
  if (sections[state.page]) drawBar(ui, t, rect(236, TOP + 678, 1030, 48));
  return window;
}

function drawTabs(ui, t, area) {
  const {p, state} = ui;
  const widths = pages.map((page) => p.measure('body', page.name));
  const extra = (area.w - widths.reduce((sum, width) => sum + width, 0)) / pages.length;
  let x = area.x;
  pages.forEach((page, i) => {
    const tab = rect(x, area.y, widths[i] + extra, area.h);
    x = tab.right;
    const active = page.name === state.page;
    const {clicked, hovered} = ui.button(tab, `tab.${page.name}`, `${page.name}, tab`, {pressed: active});
    if (clicked) open(state, page.name);
    const on = ui.toward(`tab.${i}`, active ? 1 : 0, state.v.reduceMotion);
    if (on > 0.01) {
      p.gradient(rect(tab.x + 1.5, tab.y + 1.5, tab.w - 3, tab.h - 3), alpha(t.accent, 0.06 * on), alpha(t.accent, 0.5 * on), true);
      const line = rect(tab.x + 2, tab.bottom - 3, tab.w - 4, 3);
      glow(p, line, t.accent, 1.5, on);
      p.fill(line, alpha(t.accent2, on), 1.5);
    }
    const ink = active || hovered ? t.ink : t.ink2;
    const left = tab.x + (extra - 22) / 2;
    p.icon(page.icon, left, tab.cy - 8, 16, active ? t.accent2 : ink);
    p.text('body', rect(left + 22, tab.y, tab.w, tab.h), page.name, ink);
  });
}

// WayfinderLayout.DrawBar and KeptSettings.cs
function drawBar(ui, t, bar) {
  const {state} = ui;
  panel(ui.p, t, bar, 12);
  const disabled = JSON.stringify(state.v) === JSON.stringify(state.kept);
  const p = disabled ? ui.p.faded(0.45) : ui.p;
  const [apply, cancel] = [rect(bar.right - 278, bar.y + 7, 150, 34), rect(bar.right - 118, bar.y + 7, 110, 34)];
  const applied = ui.button(apply, 'apply', 'Apply changes', {disabled});
  const cancelled = ui.button(cancel, 'cancel', 'Cancel', {disabled});
  drawButton(p, t, apply, 'Apply changes', t.accent, true, applied.hovered);
  drawButton(p, t, cancel, 'Cancel', t.accent, false, cancelled.hovered);
  if (applied.clicked) {
    state.kept = {...state.v};
    ui.say('Changes applied');
  } else if (cancelled.clicked) {
    state.v = {...state.kept};
    ui.say('Back to the last applied settings');
  }
}

// MenuShell.DrawSearch: the matches take the page's place.
function drawMatches(ui, t) {
  const {p, state} = ui;
  const found = Object.entries(sections)
    .flatMap(([page, list]) => list.flatMap((section) => section.rows.map((row) => ({page, section: section.title, label: row.label}))))
    .filter(({label}) => label.toLowerCase().includes(state.find.trim().toLowerCase()))
    .slice(0, 12);
  if (!found.length) p.text('body', rect(LEFT, PAGE, 600, 40), 'No matches', t.ink2);
  found.forEach(({page, section, label}, i) => {
    const row = rect(LEFT, PAGE + i * 42, 1006, 38);
    const {clicked, hovered} = ui.button(row, `find.${label}`, `${label}, ${page}`);
    if (clicked) Object.assign(state, {page, find: ''});
    p.fill(row, hovered ? t.surface3 : t.surface, 8);
    p.text('body', rect(row.x + 16, row.y, 400, row.h), label, t.ink);
    p.text('caption', rect(row.x, row.y, row.w - 16, row.h), `${page} / ${section}`, t.ink2, 'right');
  });
}

// WayfinderLayout.Widgets.cs: Switch
function switchRow(ui, t, row, label, id, on, change, {disabled, help} = {}) {
  const p = disabled ? ui.p.faded(0.45) : ui.p;
  p.text('body', row, label, t.ink);
  const area = rect(row.right - 46, row.y, 46, row.h);
  const {clicked, hovered} = ui.button(area, id, label, {pressed: on, disabled, tip: help});
  if (clicked) change(!on);
  drawSwitch(p, t, area, ui.toward(id, on ? 1 : 0, ui.state.v.reduceMotion), hovered);
}

// Controls/WayfinderSlider.cs
function sliderRow(ui, t, row, {label, key, min, max, step, suffix}, disabled) {
  const p = disabled ? ui.p.faded(0.45) : ui.p;
  const track = rect(row.right - 240, row.y, 152, row.h);
  const {value, hovered} = ui.slider(track, key, label, ui.state.v[key], min, max, step, disabled);
  if (value !== ui.state.v[key]) set(ui, {[key]: value});
  p.text('body', row, label, t.ink);
  rail(p, t, track, (value - min) / (max - min), hovered);
  drawValue(p, t, rect(row.right - 70, row.y, 70, row.h), value + suffix);
}

// Controls/Keycap.cs
const modes = ['Hold', 'Toggle', 'Always', 'Off'];
function bindRow(ui, t, row, {label, key}) {
  const {p, state} = ui;
  if (state.capturing === key) {
    const pressed = ui.key();
    if (pressed) {
      if (pressed !== 'Escape') set(ui, {[key]: pressed === 'Backspace' ? 'None' : pressed.length === 1 ? pressed.toUpperCase() : pressed});
      state.capturing = null;
    }
  }
  const waiting = state.capturing === key;
  const text = waiting ? 'Press a key' : state.v[key];
  const width = Math.max(38, p.measure('body', text) + 24);
  const cap = rect(row.right - width, row.y, width, row.h - 2);
  p.text('body', row, label, t.ink);
  const {clicked, hovered} = ui.button(cap, key, `${label}: ${text}`, {tip: 'Click, then press a key. Esc keeps the old one, Backspace clears it.'});
  if (clicked) state.capturing = waiting ? null : key;
  keycap(p, t, cap, text, waiting, hovered);
  const area = rect(cap.x - 88, row.y, 76, row.h);
  const current = state.v[`${key}Mode`];
  const mode = ui.button(area, `${key}Mode`, `${label}, mode: ${current}`);
  if (mode.clicked) set(ui, {[`${key}Mode`]: modes[(modes.indexOf(current) + 1) % modes.length]});
  p.text('caption', area, current, mode.hovered ? t.accent2 : t.ink2, 'right');
}

// The pages made from attributes: sections from wayfinderData, and a picture on the right.
function drawSettings(ui, t) {
  const {p, state} = ui;
  const bottom = [PAGE, PAGE];
  const place = (column, height) => {
    const area = rect(column ? 752 : LEFT, bottom[column], column ? 502 : 490, height);
    bottom[column] = area.bottom + 12;
    return area;
  };
  sections[state.page].forEach(({title, icon, column, rows}) => {
    const area = place(column, 66 + rows.length * 50);
    card(p, t, area, icon, title);
    rows.forEach((row, i) => {
      const line = rect(area.x + 18, area.y + 54 + i * 50, area.w - 36, 40);
      const disabled = Boolean(row.off?.(state.v));
      if (row.kind === 'toggle') switchRow(ui, t, line, row.label, row.key, state.v[row.key], (on) => set(ui, {[row.key]: on}), {disabled, help: helpFor(row.key)});
      else if (row.kind === 'slider') sliderRow(ui, t, line, row, disabled);
      else bindRow(ui, t, line, row);
    });
  });
  const {draw, height, title, icon} = views[state.page];
  const area = place(1, height + 76);
  card(p, t, area, icon, title);
  draw(ui, t, rect(area.x + 18, area.y + 54, area.w - 36, height));
  drawFooter(ui, t, LEFT, 738, TOP + 702, 'wayfinder.json', () => {
    state.v = {...defaults};
  });
}

// Controls/LivePreview.cs
function drawLive(ui, t, area) {
  const {p, state} = ui;
  const {v} = state;
  const metre = 190 / (ui.toward('camera', v.cameraDistance, v.reduceMotion) + 2);
  const [x, y] = [area.x + area.w * 0.36, area.bottom - 34];
  const reach = ui.toward('reach', v.interactionRange, v.reduceMotion) * metre;
  const traveller = (q, dx) => q.stand(x + dx, y + metre * 0.1, metre * 6.2, ui.pictures.character);
  p.fill(area, t.surface2, 12);
  p.image(area, ui.pictures.view, 12);
  p.clip(rect(area.x + 2, area.y + 2, area.w - 4, area.h - 4), () => {
    p.disc(x, y, reach, alpha(t.accent, 0.22), reach * 0.3);
    p.circle(x, y, reach, t.accent2, 2, reach * 0.3);
    const shake = v.reduceCameraShake ? 0 : v.cameraShake * 0.14;
    if (shake) [-shake, shake].forEach((dx) => traveller(p.faded(0.25), dx));
    traveller(p, 0);
  });
  frame(p, t, area, t.accentLine);
  drawValue(p, t, rect(area.right - 122, area.bottom - 42, 110, 30), `Camera: ${v.cameraDistance} m`);
  drawValue(p, t, rect(area.right - 122, area.bottom - 78, 110, 30), `Range: ${v.interactionRange} m`);
}

// Controls/HudPreview.cs
const drawHud = (ui, t, area) => scene(ui, t, rect(area.x + 1, area.y + 1, area.w - 2, area.h - 2), ui.state.v, t.accentLine);

// Controls/KeyMap.cs
function drawKeyMap(ui, t, area) {
  const {p, state} = ui;
  const actions = sections.Controls[0].rows;
  const used = actions.map(({key}) => state.v[key]);
  const size = (area.w - 54) / 10;
  ['QWERTYUIOP', 'ASDFGHJKL', 'ZXCVBNM'].forEach((letters, row) =>
    [...letters].forEach((key, i) => keycap(p, t, rect(area.x + row * size * 0.4 + i * (size + 6), area.y + row * (size + 8), size, size), key, used.includes(key))),
  );
  const top = area.y + 3 * (size + 8) + 22;
  actions.forEach(({label, key}, i) => {
    const line = rect(area.x, top + i * 32, area.w, 30);
    p.diamond(line.x + 6, line.cy, 5, t.accent);
    p.text('caption', rect(line.x + 22, line.y, 200, 30), label, t.ink2);
    p.line(line.x + 34 + p.measure('caption', label), line.cy + 1, line.right - p.measure('body', state.v[key]) - 12, line.cy + 1, t.line2);
    p.text('body', line, state.v[key], t.ink, 'right');
  });

  const arrow = (x, y, dx, dy) => {
    const length = Math.hypot(dx, dy);
    const [ux, uy] = [dx / length, dy / length];
    p.line(x, y, x + dx - ux * 8, y + dy - uy * 8, t.accent, 2);
    p.polygon([[x + dx, y + dy], [x + dx - ux * 11 - uy * 6, y + dy - uy * 11 + ux * 6], [x + dx - ux * 11 + uy * 6, y + dy - uy * 11 - ux * 6]], t.accent);
  };
  const [x, y] = [area.x + area.w * 0.36, (top + 112 + area.bottom) / 2 - 14];
  const reach = 34 + 7 * ui.toward('mouse', state.v.mouseSensitivity, state.v.reduceMotion);
  p.fill(rect(x - 24, y - 36, 48, 72), t.surface3, 24);
  p.border(rect(x - 24, y - 36, 48, 72), t.ink2, 24, 1.4);
  p.line(x, y - 36, x, y - 6, t.ink3);
  p.fill(rect(x - 3, y - 24, 6, 14), t.accent, 3);
  arrow(x + 28, y, reach, 0);
  arrow(x - 28, y, -reach, 0);
  p.text('caption', rect(x - 100, y + 48, 200, 20), 'Mouse sensitivity', t.ink2, 'center');
  const camera = area.x + area.w * 0.84;
  const way = state.v.invertCameraY ? 1 : -1;
  p.icon('Eye', camera - 13, y - 13, 26, t.ink2);
  arrow(camera, y + 18 * way, 0, 32 * way);
  p.text('caption', rect(camera - 60, y + 48, 120, 20), 'Camera Y', t.ink2, 'center');
}

const views = {
  Gameplay: {draw: drawLive, height: 276, title: 'Live preview', icon: 'Monitor'},
  'World & HUD': {draw: drawHud, height: 478, title: 'Live preview', icon: 'Monitor'},
  Controls: {draw: drawKeyMap, height: 478, title: 'Your keys', icon: 'Eye'},
};

// WayfinderShapes.Sheet
const sheet = (p, t, area, icon, title) => card(p, t, area, icon, title, 25);

// OverviewPage.cs
function drawOverview(ui, t) {
  const {p, state} = ui;
  const valley = rect(252, PAGE + 4, 990, 378);
  p.fill(valley, t.surface2, 12);
  p.image(valley, ui.pictures.view, 12);
  p.clip(valley, () => p.gradient(rect(valley.x, valley.y, valley.w * 0.62, valley.h), alpha(t.base, 0.88), alpha(t.base, 0)), 12);
  frame(p, t, valley, t.accentLine, true);

  const x = valley.x + 28;
  p.text('caption', rect(x, valley.y + 24, 400, 22), 'Demo session · Offline · Sample data', t.ink2);
  p.text('body', rect(x, valley.y + 76, 400, 22), 'Current region', t.accent2);
  p.textAt(x - 1, valley.y + 100, 'Northreach Valley', t.ink, 38);
  [['Session time', '00:42:18'], ['Active profile', activeProfile(state.v)]].forEach(([label, value], i) => {
    const [fx, fy] = [x + i * 170, valley.bottom - 78];
    p.fill(rect(fx, fy, 3, 50), t.accent, 1.5);
    p.text('caption', rect(fx + 14, fy, 150, 20), label, t.ink2);
    p.textAt(fx + 14, fy + 24, value, t.ink, 20);
  });
  const place = rect(valley.right - 214, valley.bottom - 50, 196, 32);
  p.fill(place, t.surface, 8);
  p.diamond(place.x + 18, place.cy, 6, t.accent);
  p.text('body', rect(place.x + 34, place.y, 160, place.h), 'Old watchtower', t.ink);

  const [left, right] = [rect(LEFT, PAGE + 400, 492, 207), rect(754, PAGE + 400, 492, 207)];
  const row = (i) => rect(left.x + 18, left.y + 50 + i * 50, 456, 40);
  sheet(p, t, left, 'Sliders', 'Quick settings');
  switchRow(ui, t, row(0), 'Enhanced interaction hints', 'q.hints', state.v.interactionHints, (on) => set(ui, {interactionHints: on}));
  switchRow(ui, t, row(1), 'Auto-pickup common materials', 'q.pickup', state.v.enableAutoPickup && state.v.commonMaterials, (on) =>
    set(ui, on ? {commonMaterials: true, enableAutoPickup: true} : {commonMaterials: false}),
  );
  switchRow(ui, t, row(2), 'Show world compass', 'q.compass', state.v.showCompass, (on) => set(ui, {showCompass: on}));

  sheet(p, t, right, 'Crosshair', 'Current objective');
  const [ox, oy] = [right.x + 18, right.y + 50];
  p.textAt(ox, oy + 4, 'Reach the old watchtower', t.ink, 19);
  p.text('caption', rect(ox, oy + 44, 120, 20), 'Distance', t.ink2);
  p.textAt(ox, oy + 66, '420 m', t.accent, 34);
  p.text('caption', rect(ox + 150, oy + 44, 120, 20), 'Direction', t.ink2);
  p.textAt(ox + 150, oy + 74, 'North-East', t.ink, 22);
  rose(p, t, right.right - 70, oy + 60, 46, 1);
}

// WayfinderLayout.Widgets.cs: Button
function pageButton(ui, t, area, label, id = label, danger = false) {
  const {clicked, hovered} = ui.button(area, id, id);
  drawButton(ui.p, t, area, label, danger ? t.danger : t.accent, !danger, hovered);
  return clicked;
}

// ActivityLogPage.cs, CategoryChart.cs
function drawLog(ui, t) {
  const {p, state} = ui;
  const shown = state.rows.slice(-8); // the sample's table scrolls; this copy shows the newest eight
  const table = rect(266, PAGE + 50, 962, 26 + 24 * shown.length);
  const log = rect(LEFT, PAGE, 998, table.h + 118);
  sheet(p, t, log, 'Layers', 'Recent pickups');
  p.fill(table, t.surface2, 8);
  p.border(table, t.line2, 8);
  const line = (y, h, cells, style, colour) => {
    p.text(style, rect(table.x + 10, y, 300, h), cells[0], colour);
    p.text(style, rect(table.x + 376, y, 300, h), cells[1], colour);
    p.text(style, rect(table.x, y, 832, h), String(cells[2]), colour, 'right');
    p.text(style, rect(table.x, y, 952, h), cells[3], colour, 'right');
  };
  line(table.y, 26, ['Item', 'Category', 'Quantity', 'Time'], 'caption', t.ink3);
  shown.forEach((cells, i) => line(table.y + 26 + i * 24, 24, cells, 'body', t.ink));
  if (pageButton(ui, t, rect(266, table.bottom + 16, 190, 36), 'Add sample pickup')) state.rows = [...state.rows, samplePickup];
  if (pageButton(ui, t, rect(470, table.bottom + 16, 130, 36), 'Clear log', 'Clear log', true)) {
    state.rows = [];
    ui.say('Log cleared');
  }

  const chart = rect(LEFT, log.bottom + 12, 998, 250);
  sheet(p, t, chart, 'Bolt', 'Pickups per category');
  const counts = categories.map((category) => state.rows.filter((r) => r[1] === category).length);
  const highest = Math.max(1, ...counts);
  const width = (962 - 64) / 3;
  categories.forEach((category, i) => {
    const [x, y] = [266 + i * (width + 32), chart.y + 50];
    pickupSign(p, t, x + 34, y + 58, category);
    p.textAt(x + 84, y + 22, String(counts[i]), t.ink, 38);
    p.text('caption', rect(x + 84, y + 70, 200, 20), category, t.ink2);
    const bar = rect(x, y + 150, width * ui.toward(`chart.${i}`, counts[i] / highest, state.v.reduceMotion), 10);
    p.fill(rect(x, bar.y, width, 10), t.rail, 5);
    if (bar.w < 1) return;
    glow(p, bar, t.accent, 5, 0.8, 5);
    p.fill(bar, t.accent, 5);
  });
}

// ProfilesPage.cs
function drawProfiles(ui, t) {
  const {p, state} = ui;
  const width = (998 - 28) / 3;
  profiles.forEach((profile, i) => {
    const area = rect(LEFT + i * (width + 14), PAGE, width, 498);
    const active = activeProfile(state.v) === profile.name;
    panel(p, t, area, 12);
    scene(ui, t, rect(area.x + 12, area.y + 12, area.w - 24, 310), {...defaults, ...profile.values}, active ? t.accent2 : t.line2, active);
    const x = area.x + 18;
    p.textAt(x, area.y + 332, profile.name, active ? t.accent2 : t.ink, 21);
    profile.lines.forEach((line, n) => p.text('body', rect(x, area.y + 364 + n * 21, 290, 21), line, t.ink2));
    const button = rect(x, area.bottom - 50, area.w - 36, 36);
    if (active) {
      p.line(button.x, button.y, button.right, button.y, t.line2);
      p.diamond(button.x + 8, button.cy + 2, 7, t.accent);
      p.text('caption', rect(button.x + 26, button.y + 2, 100, 36), 'Active', t.accent2);
    } else if (pageButton(ui, t, button, 'Apply profile', `Apply profile ${profile.name}`)) {
      set(ui, profile.values);
      ui.say(`${profile.name} applied`);
    }
  });
  sheet(p, t, rect(LEFT, PAGE + 512, 998, 106), 'Eye', 'Menu accessibility');
  switchRow(ui, t, rect(266, PAGE + 562, 474, 40), 'High contrast', 'highContrast', state.v.highContrast, (on) => set(ui, {highContrast: on}));
  switchRow(ui, t, rect(754, PAGE + 562, 474, 40), 'Reduce motion', 'reduceMotion', state.v.reduceMotion, (on) => set(ui, {reduceMotion: on}));
}

// AboutPage.cs
function drawAbout(ui, t) {
  const {p} = ui;
  const page = rect(LEFT, PAGE, 998, 590);
  panel(p, t, rect(page.x + 2, page.y + 2, page.w - 4, page.h - 4), 12);
  rose(p, t, page.cx, page.y + 148, 108, 0);
  p.textAt(page.cx, page.y + 278, 'Wayfinder – Complex sample', t.ink, 30, 'center');
  p.text('caption', rect(page.x, page.y + 322, page.w, 24), 'Offline UI demonstration. All world and pickup data is simulated.', t.ink2, 'center');
  const grid = rect(page.x + 120, page.y + 390, page.w - 240, 116);
  p.line(grid.x, grid.y, grid.right, grid.y, t.line2);
  p.line(grid.x, grid.bottom, grid.right, grid.bottom, t.line2);
  p.diamond(grid.cx, grid.y, 6, t.accent);
  features.forEach(([icon, label], i) => {
    const [x, y] = [grid.x + ((i % 3) * grid.w) / 3 + 14, grid.y + 14 + Math.floor(i / 3) * 46];
    p.icon(icon, x, y + 12, 18, t.accent);
    p.text('body', rect(x + 30, y, 200, 42), label, t.ink);
  });
}

// HudPanels.cs
function drawPanels(ui, t) {
  const {p, state} = ui;
  const hud = (x, name, draw) => {
    panel(p, t, rect(x, 2, 250, 108), 12);
    p.text('caption', rect(x + 14, 2, 200, 28), name, t.ink);
    draw(p, t, rect(x + 12, 38, 226, 60), state.v);
  };
  if (state.v.showCompass) hud(0, 'Compass', compass);
  if (state.v.showStaminaBar) hud(266, 'Stamina', stamina);
}

const drawn = {Overview: drawOverview, 'Activity Log': drawLog, Profiles: drawProfiles, About: drawAbout};

function draw(ui) {
  const {state} = ui;
  const theme = state.v.highContrast ? contrast : normal;
  drawPanels(ui, theme);
  const window = drawWindow(ui, theme);
  if (state.find.trim()) drawMatches(ui, theme);
  else (drawn[state.page] ?? drawSettings)(ui, theme);
  ui.p.border(window, theme.accentLine, 16, 1.4);
}

export default function WayfinderDemo() {
  return <LiveMenu label="Wayfinder, live copy" width={WIDTH} height={HEIGHT} {...{pages, makeState, draw, fonts, pictures}} />;
}
