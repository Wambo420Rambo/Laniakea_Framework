// The pictures of the live Wayfinder menu: WayfinderShapes.cs, HudView.cs, Keycap.cs and CategoryChart.cs.
import {alpha, rect} from './painter';
import {glow} from './neon';

/** `heading`: which of the eight points is lit (0 = north, 1 = north-east). */
export function rose(p, t, cx, cy, radius, heading) {
  for (let layer = 5; layer >= 1; layer--) p.disc(cx, cy, radius * (0.5 + layer * 0.12), alpha(t.accent, 0.05));
  p.circle(cx, cy, radius * 0.72, t.accentLine, 1.4);
  [1, 3, 5, 7, 0, 2, 4, 6].forEach((point) => {
    const [dx, dy] = [Math.sin((point * Math.PI) / 4), -Math.cos((point * Math.PI) / 4)];
    const length = radius * (point % 2 ? 0.6 : 1);
    const tip = [cx + dx * length, cy + dy * length];
    const side = (way) => [cx + (dx * 0.18 - dy * 0.12 * way) * radius, cy + (dy * 0.18 + dx * 0.12 * way) * radius];
    p.polygon([[cx, cy], side(1), tip], point === heading ? t.ink : t.accent);
    p.polygon([[cx, cy], tip, side(-1)], point === heading ? t.accent2 : alpha(t.accent, 0.55));
  });
  p.disc(cx, cy, radius * 0.09, t.ink);
}

export function frame(p, t, r, colour, lit = false) {
  if (lit) glow(p, r, t.accent, 12);
  p.border(r, colour, 12, 1.4);
}

// KeycapControl.DrawCap
export function keycap(p, t, r, text, lit, hovered) {
  if (lit) glow(p, r, t.accent, 5, 0.9, 5);
  p.fill(rect(r.x, r.y + 4, r.w, r.h), lit ? alpha(t.accent, 0.45) : t.surface2, 5);
  p.fill(rect(r.x, r.y, r.w, r.h - 1), lit ? t.accent : t.surface3, 5);
  p.border(rect(r.x, r.y, r.w, r.h - 1), lit ? t.accent2 : hovered ? t.accent : t.line2, 5);
  p.text('body', rect(r.x, r.y, r.w, r.h - 2), text, lit ? t.base : t.ink, 'center');
}

// HudView.cs: `v` needs hudScale and hudOpacity.
export function compass(painter, t, r, v) {
  const p = painter.faded(v.hudOpacity / 100);
  const size = (15 * v.hudScale) / 100;
  const bottom = r.y + size * 1.6;
  const half = r.w / 2;
  p.gradient(rect(r.x, r.y, half, size * 1.6), alpha(t.base, 0), alpha(t.base, 0.75));
  p.gradient(rect(r.cx, r.y, half, size * 1.6), alpha(t.base, 0.75), alpha(t.base, 0));
  for (let mark = -4; mark <= 4; mark++)
    if (mark % 3) p.line(r.cx + mark * r.w * 0.115, bottom - size / 2, r.cx + mark * r.w * 0.115, bottom - 2, t.ink2, 1.5);
  [['N', -0.345], ['NE', 0], ['E', 0.345]].forEach(([text, at]) => p.textAt(r.cx + at * r.w, r.y + size * 0.2, text, at ? t.ink2 : t.accent2, size, 'center', true));
  p.diamond(r.cx, bottom, (4 * v.hudScale) / 100, t.accent);
  p.textAt(r.cx, bottom + size * 0.45, 'Old watchtower · 420 m', t.ink, size * 0.9, 'center', true);
}

export function stamina(painter, t, r, v) {
  const p = painter.faded(v.hudOpacity / 100);
  const scale = v.hudScale / 100;
  p.textAt(r.x, r.y, '72 / 100', t.ink, 15 * scale, 'left', true);
  const [top, height, width] = [r.y + 21 * scale, 10 * scale, r.w / 10];
  const fields = (colour) => {
    for (let x = r.x, i = 0; i < 10; i++, x += width) p.polygon([[x + 4, top], [x + width, top], [x + width - 4, top + height], [x, top + height]], colour);
  };
  fields(alpha(t.base, 0.75));
  p.clip(rect(r.x, top, r.w * 0.72, height + 1), () => fields(t.mint));
}

/** HudView.DrawScene: the valley with the parts of the HUD that are on. */
export function scene(ui, t, r, v, colour, lit) {
  const scale = v.hudScale / 100;
  const width = Math.min(210 * scale, r.w - 32);
  ui.p.fill(r, t.surface3, 12);
  ui.p.image(r, ui.pictures.view, 12);
  ui.p.clip(r, () => {
    if (v.showCompass) compass(ui.p, t, rect(r.cx - width / 2, r.y + 16, width, 58 * scale), v);
    if (v.showObjectiveMarker) {
      const p = ui.p.faded(v.hudOpacity / 100);
      const [x, y] = [r.x + 0.72 * r.w, r.y + 0.27 * r.h];
      p.diamond(x, y, 12 * scale, t.base);
      p.diamond(x, y, 10 * scale, t.accent);
      p.diamond(x, y, 4 * scale, t.base);
      p.textAt(x, y + 15 * scale, '420 m', t.ink, 15 * scale, 'center', true);
    }
    if (v.showStaminaBar) stamina(ui.p, t, rect(r.x + 18, r.bottom - 18 - 34 * scale, width, 34 * scale), v);
  });
  frame(ui.p, t, r, colour, lit);
}

// CategoryChart.DrawSign: ore, a leaf and a seal.
export function pickupSign(p, t, cx, cy, category) {
  const shape = (points, colour) => p.polygon(points.map(([x, y]) => [cx + x, cy + y]), colour);
  p.disc(cx, cy, 32, t.surface2);
  p.circle(cx, cy, 32, t.line2, 1.4);
  if (category === 'Common material') {
    shape([[-17, 9], [-12, -8], [1, -15], [14, -7], [17, 8], [5, 15], [-9, 15]], t.ink3);
    shape([[-12, -8], [1, -15], [4, -2], [-6, 3]], t.ink2);
    shape([[4, -2], [14, -7], [17, 8], [7, 8]], t.accent);
  } else if (category === 'Rare material') {
    shape([[0, -19], [10, -8], [11, 4], [0, 15], [-11, 4], [-10, -8]], t.mint);
    p.line(cx, cy - 14, cx, cy + 20, t.surface2, 2);
    p.line(cx, cy + 2, cx + 7, cy - 5, t.surface2, 1.5);
    p.line(cx, cy + 2, cx - 7, cy - 5, t.surface2, 1.5);
  } else {
    p.disc(cx, cy, 18, t.accent);
    p.circle(cx, cy, 13, t.surface2, 1.5);
    p.diamond(cx, cy, 8, t.surface2);
  }
}
