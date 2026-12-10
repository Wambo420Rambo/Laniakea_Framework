// Neon.cs, the look both menus share, and the card Laniakea UI draws around a section.
import {alpha, inset, mix, rect} from './painter';

const white = [255, 255, 255, 1];

export function glow(p, r, colour, radius, strength = 1, reach = 7) {
  for (let i = 1; i <= reach; i++) {
    const fade = 1 - (i - 1) / reach;
    p.border(inset(r, -i), alpha(colour, 0.26 * fade * fade * strength), radius + i, 1.5);
  }
}

function edge(p, t, r, radius, strength) {
  const [bright, clear, half] = [alpha(t.accent2, strength), alpha(t.accent2, 0), r.w / 2 - radius];
  p.gradient(rect(r.x + radius, r.y, half, 1.5), clear, bright);
  p.gradient(rect(r.cx, r.y, half, 1.5), bright, clear);
}

export function panel(p, t, r, radius, on = 0, hovered = false) {
  if (on > 0) glow(p, r, t.accent, radius, on);
  p.fill(r, t.surface, radius);
  if (hovered) p.fill(r, t.hover, radius);
  p.fill(r, alpha(t.accent, 0.24 * on), radius);
  p.border(r, mix(hovered ? t.accentLine : t.line, t.accent, on), radius, 1 + 0.4 * on);
  edge(p, t, r, radius, 0.7 + 0.3 * on);
}

export function drawSwitch(p, t, r, on, hovered) {
  const pill = rect(r.right - 46, r.cy - 12, 46, 24);
  if (on > 0) glow(p, pill, t.accent, 12, on, 5);
  p.fill(pill, mix(t.surface2, t.accent, on), 12);
  p.border(pill, mix(hovered ? t.accent : t.line2, t.accent2, on), 12, 1.2);
  p.disc(pill.x + 12 + 22 * on, pill.cy, 8, mix(t.ink2, white, on));
}

export function rail(p, t, track, part, active) {
  const all = rect(track.x, track.cy - 2.5, track.w, 5);
  const filled = rect(all.x, all.y, Math.max(5, all.w * part), 5);
  p.fill(all, t.rail, 2.5);
  glow(p, filled, t.accent, 2.5, 0.7, 4);
  p.fill(filled, t.accent, 2.5);
  const x = all.x + all.w * part;
  p.disc(x, all.cy, active ? 14 : 11, alpha(t.accent, 0.3));
  p.disc(x, all.cy, 8, t.accent);
  p.disc(x, all.cy, 5, t.accent2);
}

export function drawValue(p, t, r, text) {
  const box = rect(r.x, r.cy - 14, r.w, 28);
  p.fill(box, t.surface2, 6);
  p.border(box, t.line2, 6);
  p.text('body', box, text, t.ink, 'center');
}

export function drawButton(p, t, r, text, colour, main, hovered) {
  if (main || hovered) glow(p, r, colour, 8, hovered ? 1 : 0.6);
  p.fill(r, main ? colour : alpha(hovered ? colour : t.surface2, hovered ? 0.3 : 0.85), 8);
  p.border(r, main ? t.accent2 : hovered ? colour : t.line2, 8, 1.2);
  p.text('body', r, text, main ? alpha(t.base, 1) : t.ink, 'center');
}

/** Draws the X and closes the menu when it is clicked. */
export function closeButton(ui, t, r) {
  const {p} = ui;
  const {clicked, hovered} = ui.button(r, 'close', 'Close');
  if (clicked) ui.close();
  panel(p, t, r, 8, hovered ? 1 : 0);
  const ink = hovered ? t.ink : t.ink2;
  p.line(r.cx - 5, r.cy - 5, r.cx + 5, r.cy + 5, ink, 1.8);
  p.line(r.cx + 5, r.cy - 5, r.cx - 5, r.cy + 5, ink, 1.8);
}

/** `y`: the middle of the heading, from the card's top. */
export function card(p, t, r, icon, title, y = 37) {
  p.fill(r, t.surface, 12);
  p.border(r, t.line, 12);
  p.fill(rect(r.x + 12, r.y, r.w - 24, 1), t.highlight);
  p.icon(icon, r.x + 18, r.y + y - 7, 14, t.ink2);
  p.text('caption', rect(r.x + 40, r.y + y - 11, 300, 22), title.toUpperCase(), t.ink2);
}
