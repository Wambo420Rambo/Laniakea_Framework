// A small copy of Laniakea UI's Painter for a <canvas>, so the live menus can be
// drawn with the same calls as the C# samples. Colours are [r, g, b, alpha 0..1].

export const rgb = (hex, alpha = 1) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16)).concat(alpha);
export const alpha = (colour, a) => [colour[0], colour[1], colour[2], a];
export const mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * t);
const css = ([r, g, b, a]) => `rgba(${Math.round(r)},${Math.round(g)},${Math.round(b)},${a})`;

/** x, y, w, h with the edges and the centre worked out, like Rect. */
export const rect = (x, y, w, h) => ({x, y, w, h, right: x + w, bottom: y + h, cx: x + w / 2, cy: y + h / 2});
export const inset = (r, by) => rect(r.x + by, r.y + by, r.w - by * 2, r.h - by * 2);

/** Every accent colour from one, like Theme.WithAccent. */
export function accents(accent) {
  const accent2 = mix(accent, [255, 255, 255, 1], 0.42);
  return {accent, accent2, tint: alpha(accent, 0.14), tintStrong: alpha(accent, 0.28), accentLine: alpha(accent, 0.55)};
}

export class Painter {
  /** `styles`: {title, body, caption}, each {family, weight, size}. `icons` collects the icons, which are SVG. */
  constructor(ctx, styles, icons) {
    Object.assign(this, {ctx, styles, icons});
  }

  faded(by) {
    const copy = new Painter(this.ctx, this.styles, this.icons);
    copy.fade = by * (this.fade ?? 1);
    return copy;
  }

  paint(colour) {
    this.ctx.fillStyle = css(this.fade ? alpha(colour, colour[3] * this.fade) : colour);
    this.ctx.fill();
  }

  stroke(colour, width = 1) {
    this.ctx.strokeStyle = css(this.fade ? alpha(colour, colour[3] * this.fade) : colour);
    this.ctx.lineWidth = width;
    this.ctx.stroke();
  }

  fill(r, colour, radius = 0) {
    this.ctx.beginPath();
    this.ctx.roundRect(r.x, r.y, Math.max(0, r.w), r.h, radius);
    this.paint(colour);
  }

  border(r, colour, radius = 0, width = 1) {
    this.ctx.beginPath();
    this.ctx.roundRect(r.x + 0.5, r.y + 0.5, r.w - 1, r.h - 1, radius);
    this.stroke(colour, width);
  }

  /** From the left to the right colour, or from top to bottom with `down`. */
  gradient(r, from, to, down = false) {
    const g = this.ctx.createLinearGradient(r.x, r.y, down ? r.x : r.right, down ? r.bottom : r.y);
    const f = this.fade ?? 1;
    g.addColorStop(0, css(alpha(from, from[3] * f)));
    g.addColorStop(1, css(alpha(to, to[3] * f)));
    this.ctx.fillStyle = g;
    this.ctx.fillRect(r.x, r.y, r.w, r.h);
  }

  /** From top over middle to bottom, rounded on the left; `fade` more pixels to the right it has run out. */
  shade(r, colours, radius, fade) {
    const strip = (x, width, strength, corners) => {
      const g = this.ctx.createLinearGradient(0, r.y, 0, r.bottom);
      colours.forEach((c, i) => g.addColorStop(i / (colours.length - 1), css(alpha(c, c[3] * strength))));
      this.ctx.fillStyle = g;
      this.ctx.beginPath();
      this.ctx.roundRect(x, r.y, width, r.h, corners);
      this.ctx.fill();
    };
    const right = Math.round(r.right);
    strip(r.x, right - r.x, 1, [radius, 0, 0, radius]);
    for (let x = 0; x < fade; x += 2) strip(right + x, 2, 1 - (x + 1) / fade, 0);
  }

  /** Fills `r` with a picture; what doesn't fit is cut off evenly on both sides. False while it loads. */
  image(r, picture, radius = 0) {
    if (!picture) return false;
    const scale = Math.max(r.w / picture.width, r.h / picture.height);
    const [w, h] = [r.w / scale, r.h / scale];
    this.clip(r, () => this.ctx.drawImage(picture, (picture.width - w) / 2, (picture.height - h) / 2, w, h, r.x, r.y, r.w, r.h), radius);
    return true;
  }

  /** The whole picture, `height` high, standing on the point x, y. */
  stand(x, y, height, picture) {
    if (!picture) return;
    const width = (height * picture.width) / picture.height;
    this.ctx.globalAlpha = this.fade ?? 1;
    this.ctx.drawImage(picture, x - width / 2, y - height, width, height);
    this.ctx.globalAlpha = 1;
  }

  path(points, closed) {
    this.ctx.beginPath();
    points.forEach(([x, y], i) => (i ? this.ctx.lineTo(x, y) : this.ctx.moveTo(x, y)));
    if (closed) this.ctx.closePath();
  }

  polygon(points, colour) {
    this.path(points, true);
    this.paint(colour);
  }

  polyline(points, colour, width = 1, closed = false) {
    this.path(points, closed);
    this.stroke(colour, width);
  }

  line(x1, y1, x2, y2, colour, width = 1) {
    this.polyline([[x1, y1], [x2, y2]], colour, width);
  }

  disc(x, y, radius, colour, radiusY = radius) {
    this.ctx.beginPath();
    this.ctx.ellipse(x, y, radius, radiusY, 0, 0, Math.PI * 2);
    this.paint(colour);
  }

  circle(x, y, radius, colour, width = 1, radiusY = radius) {
    this.ctx.beginPath();
    this.ctx.ellipse(x, y, radius, radiusY, 0, 0, Math.PI * 2);
    this.stroke(colour, width);
  }

  arc(x, y, radius, from, to, colour, width) {
    this.ctx.beginPath();
    this.ctx.arc(x, y, radius, from, to);
    this.stroke(colour, width);
  }

  diamond(x, y, size, colour) {
    this.polygon([[x, y - size], [x + size, y], [x, y + size], [x - size, y]], colour);
  }

  chevron(x, y, size, way, colour) {
    this.polyline([[x - (way * size) / 4, y - size / 2], [x + (way * size) / 4, y], [x - (way * size) / 4, y + size / 2]], colour, 1.6);
  }

  clip(r, draw, radius = 0) {
    this.ctx.save();
    this.ctx.beginPath();
    this.ctx.roundRect(r.x, r.y, Math.max(0, r.w), r.h, radius);
    this.ctx.clip();
    draw();
    this.ctx.restore();
  }

  icon(name, x, y, size, colour) {
    this.icons.push({name, x, y, size, colour: css(colour)});
  }

  // Laniakea UI's font sizes are the height of a line; CSS wants the size of the letters.
  font(style, size) {
    const {family, weight} = this.styles[style];
    const set = (px) => {
      this.ctx.font = `${weight} ${px}px ${family}`;
    };
    set(100);
    const m = this.ctx.measureText('A');
    const line = m.fontBoundingBoxAscent + m.fontBoundingBoxDescent;
    set((size * 100) / line);
    return (size * m.fontBoundingBoxAscent) / line;
  }

  measure(style, text) {
    this.font(style, this.styles[style].size);
    return this.ctx.measureText(text).width;
  }

  /** Text in the middle of a rectangle's height; `align` is left, center or right. */
  text(style, r, text, colour, align = 'left') {
    const {size} = this.styles[style];
    const x = align === 'left' ? r.x : align === 'right' ? r.right : r.cx;
    this.textAt(x, r.cy - size / 2, text, colour, size, align, false, style);
  }

  textAt(x, y, text, colour, size, align = 'left', outline = false, style = 'body') {
    const baseline = y + this.font(style, size);
    this.ctx.textAlign = align;
    if (outline) {
      this.ctx.strokeStyle = `rgba(0,0,0,${0.75 * (this.fade ?? 1)})`;
      this.ctx.lineWidth = 2.5;
      this.ctx.lineJoin = 'round';
      this.ctx.strokeText(text, x, baseline);
    }
    this.ctx.fillStyle = css(this.fade ? alpha(colour, colour[3] * this.fade) : colour);
    this.ctx.fillText(text, x, baseline);
  }
}
