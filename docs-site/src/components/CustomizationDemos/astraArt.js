// The pictures of the live Astra menu: EquipmentArt.cs and the star of AstraScene.cs.
import {alpha} from './painter';

// Points on a 100 x 60 canvas.
const shapes = {
  'Pulse Rifle': [
    [[2, 24], [26, 24], [33, 17], [68, 17], [72, 22], [84, 22], [84, 34], [70, 34], [66, 38], [54, 38], [50, 54], [40, 54], [43, 38], [30, 36], [12, 44], [2, 44]],
    [[86, 25], [99, 25], [99, 31], [86, 31]],
    [[38, 11], [58, 11], [58, 15], [38, 15]],
  ],
  'Precision Rifle': [
    [[1, 28], [20, 26], [27, 22], [60, 22], [63, 25], [99, 25], [99, 28], [63, 30], [58, 35], [46, 35], [42, 49], [33, 49], [36, 35], [24, 34], [8, 42], [1, 42]],
    [[32, 10], [60, 12], [60, 17], [32, 19]],
    [[72, 30], [75, 30], [70, 46], [67, 46]],
  ],
  'Support Tool': [
    [[4, 20], [52, 20], [58, 14], [76, 14], [76, 40], [58, 40], [54, 36], [46, 36], [42, 52], [31, 52], [35, 36], [4, 36]],
    [[79, 10], [86, 10], [86, 44], [79, 44]],
    [[89, 16], [95, 16], [95, 38], [89, 38]],
  ],
  Sidearm: [
    [[20, 12], [84, 12], [84, 24], [52, 26], [48, 33], [40, 33], [34, 55], [17, 55], [25, 28], [20, 26]],
  ],
  Scanner: [
    [[34, 6], [66, 6], [70, 10], [70, 34], [64, 40], [58, 40], [58, 56], [42, 56], [42, 40], [36, 40], [30, 34], [30, 10]],
  ],
  'Repair Kit': [
    [[22, 10], [34, 4], [32, 14], [40, 20], [48, 14], [48, 27], [40, 32], [72, 50], [66, 58], [33, 37], [24, 34], [18, 24]],
    [[66, 8], [78, 8], [84, 18], [78, 28], [66, 28], [60, 18]],
  ],
  Shield: [
    [[50, 2], [76, 11], [74, 34], [64, 48], [50, 58], [36, 48], [26, 34], [24, 11]],
  ],
  Beacon: [
    [[46, 22], [54, 22], [64, 56], [55, 56], [50, 36], [45, 56], [36, 56]],
    [[50, 8], [56, 14], [50, 20], [44, 14]],
  ],
  'Med Kit': [
    [[38, 6], [62, 6], [62, 14], [82, 14], [82, 56], [18, 56], [18, 14], [38, 14]],
  ],
};

export function drawEquipment(p, area, item, colour, ground) {
  const scale = Math.min(area.w / 100, area.h / 60);
  const at = (x, y) => [area.cx + (x - 50) * scale, area.cy + (y - 30) * scale];
  const box = (x, y, w, h) => p.polygon([at(x, y), at(x + w, y), at(x + w, y + h), at(x, y + h)], ground);
  const arc = (x, y, radius, from, to, width) => p.arc(...at(x, y), radius * scale, from, to, colour, width * scale);
  shapes[item].forEach((shape) => p.polygon(shape.map(([x, y]) => at(x, y)), colour));
  if (item === 'Pulse Rifle') box(40, 23, 24, 4);
  if (item === 'Support Tool') box(10, 26, 30, 4);
  if (item === 'Sidearm') box(58, 17, 20, 2.5);
  if (item === 'Scanner') {
    box(35, 11, 30, 22);
    arc(50, 31, 12, -2.6, -0.5, 2);
    arc(50, 31, 6, -2.6, -0.5, 2);
  }
  if (item === 'Repair Kit') p.disc(...at(72, 18), 5 * scale, ground);
  if (item === 'Shield') p.polygon([at(50, 10), at(50, 49), at(35, 35), at(32, 16)], alpha(ground, 0.55));
  if (item === 'Beacon')
    [13, 22].forEach((radius) => {
      arc(50, 14, radius, -0.7, 0.7, 2.5);
      arc(50, 14, radius, Math.PI - 0.7, Math.PI + 0.7, 2.5);
    });
  if (item === 'Med Kit') {
    box(43, 9.5, 14, 4.5);
    box(45.5, 23, 9, 25);
    box(37.5, 31, 25, 9);
  }
}

export function drawStar(p, x, y, radius, colour) {
  const w = radius * 0.2;
  p.polygon([[x, y - radius], [x + w, y - w], [x + radius, y], [x + w, y + w], [x, y + radius], [x - w, y + w], [x - radius, y], [x - w, y - w]], colour);
}
