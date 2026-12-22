// Laniakea UI's built-in line icons (src/Laniakea/Rendering/Icons.cs), ported 1:1 to SVG
// on the same 20 × 20 grid, so the docs show exactly the shapes the menu draws.
import React from 'react';

const arc = (cx, cy, r, from, to) => {
  const x1 = cx + r * Math.cos(from);
  const y1 = cy + r * Math.sin(from);
  const x2 = cx + r * Math.cos(to);
  const y2 = cy + r * Math.sin(to);
  const large = to - from > Math.PI ? 1 : 0;
  return <path d={`M${x1} ${y1} A${r} ${r} 0 ${large} 1 ${x2} ${y2}`} />;
};
const pl = (pts, closed = false) => <polyline points={pts.map((p) => p.join(',')).join(' ')} {...(closed ? {} : {})} />;
const rays = (r1, r2, w) =>
  Array.from({length: 8}, (_, i) => {
    const a = (i * Math.PI) / 4;
    return <line key={i} x1={10 + Math.cos(a) * r1} y1={10 + Math.sin(a) * r1} x2={10 + Math.cos(a) * r2} y2={10 + Math.sin(a) * r2} strokeWidth={w} />;
  });

export const iconShapes = {
  Aim: (
    <>
      <circle cx="10" cy="10" r="6.2" strokeWidth="1.5" />
      <path d="M10 1.8V4.8M10 15.2V18.2M1.8 10H4.8M15.2 10H18.2" strokeWidth="1.5" />
      <circle cx="10" cy="10" r="1.4" fill="currentColor" stroke="none" />
    </>
  ),
  Bolt: pl([[11.2, 2], [4.6, 10.6], [8.8, 10.6], [8.4, 18], [15.2, 9.2], [10.8, 9.2], [11.2, 2]]),
  Eye: (
    <>
      <ellipse cx="10" cy="10" rx="8.2" ry="5.2" />
      <circle cx="10" cy="10" r="2.6" />
    </>
  ),
  Layers: (
    <g strokeWidth="1.3">
      {pl([[10, 2.2], [17, 5.7], [10, 9.2], [3, 5.7], [10, 2.2]])}
      {pl([[3, 10], [10, 13.5], [17, 10]])}
      {pl([[3, 14.2], [10, 17.7], [17, 14.2]])}
    </g>
  ),
  Radar: (
    <>
      <circle cx="10" cy="10" r="7.2" />
      <path d="M10 10V2.8M10 10L14.8 14.8" strokeWidth="1.3" />
      <circle cx="10" cy="10" r="1.2" fill="currentColor" stroke="none" />
    </>
  ),
  Sliders: (
    <>
      <path d="M3 5.4H17M3 10H17M3 14.6H17" strokeWidth="1.3" />
      <g fill="currentColor" stroke="none">
        <circle cx="7" cy="5.4" r="1.7" />
        <circle cx="13" cy="10" r="1.7" />
        <circle cx="6" cy="14.6" r="1.7" />
      </g>
    </>
  ),
  Shield: (
    <>
      <g strokeWidth="1.2">{pl([[10, 2.4], [16.5, 5], [16.5, 10], [13.5, 14.2], [10, 17.6], [6.5, 14.2], [3.5, 10], [3.5, 5], [10, 2.4]])}</g>
      <g strokeWidth="1.3">{pl([[7.1, 9.8], [9.1, 11.8], [12.9, 7.8]])}</g>
    </>
  ),
  Crosshair: (
    <g strokeWidth="1.2">
      <circle cx="10" cy="10" r="4.8" />
      <path d="M10 1.4V3.6M10 16.4V18.6M1.4 10H3.6M16.4 10H18.6" />
      <path d="M10 5.6V10.4M5.6 10H10.4" strokeWidth="1.1" />
    </g>
  ),
  Search: (
    <g strokeWidth="1.4">
      <circle cx="8.6" cy="8.6" r="5.2" />
      <path d="M12.6 12.6L16.8 16.8" />
    </g>
  ),
  ChevronDown: pl([[4, 7], [10, 13], [16, 7]]),
  ChevronUp: pl([[4, 13], [10, 7], [16, 13]]),
  Power: (
    <g strokeWidth="1.5">
      {arc(10, 10.8, 6.6, -Math.PI / 2 + 0.75, Math.PI * 1.5 - 0.75)}
      <path d="M10 2.2V9.6" />
    </g>
  ),
  User: (
    <>
      <circle cx="10" cy="6.8" r="3.4" />
      {arc(10, 18.2, 6.6, Math.PI * 1.08, Math.PI * 1.92)}
    </>
  ),
  Globe: (
    <>
      <circle cx="10" cy="10" r="7.4" />
      <ellipse cx="10" cy="10" rx="3.2" ry="7.4" strokeWidth="1.2" />
      <path d="M2.8 10H17.2" strokeWidth="1.2" />
    </>
  ),
  Move: (
    <g strokeWidth="1.3">
      <path d="M10 2.4V17.6M2.4 10H17.6" />
      {pl([[7.6, 4.8], [10, 2.4], [12.4, 4.8]])}
      {pl([[7.6, 15.2], [10, 17.6], [12.4, 15.2]])}
      {pl([[4.8, 7.6], [2.4, 10], [4.8, 12.4]])}
      {pl([[15.2, 7.6], [17.6, 10], [15.2, 12.4]])}
    </g>
  ),
  Sun: (
    <>
      <circle cx="10" cy="10" r="3.6" />
      {rays(5.8, 8, 1.3)}
    </>
  ),
  Monitor: (
    <g strokeWidth="1.3">
      <rect x="2.4" y="3.4" width="15.2" height="10.4" rx="1.6" />
      <path d="M10 13.8V16.6M6.6 16.6H13.4" />
    </g>
  ),
  Gear: (
    <>
      <circle cx="10" cy="10" r="2.6" />
      <circle cx="10" cy="10" r="5.6" />
      {rays(5.6, 8.2, 2.2)}
    </>
  ),
  Folder: (
    <>
      <polygon points="2.6,5.2 7.6,5.2 9.4,7 17.4,7 17.4,15.6 2.6,15.6" />
      <path d="M2.6 9.4H17.4" strokeWidth="1.1" />
    </>
  ),
  Palette: (
    <>
      {arc(10, 10, 7.4, Math.PI * 0.62, Math.PI * 2.32)}
      {pl([[12.2, 16.9], [11.2, 14.2], [13.6, 12.8], [17.2, 13.6]])}
      <g fill="currentColor" stroke="none">
        <circle cx="6.4" cy="8.6" r="1.3" />
        <circle cx="9.6" cy="5.6" r="1.3" />
        <circle cx="13.6" cy="7.4" r="1.3" />
      </g>
    </>
  ),
  Picture: (
    <>
      <rect x="2.4" y="3.6" width="15.2" height="12.8" rx="1.6" strokeWidth="1.3" />
      <g strokeWidth="1.3">{pl([[2.8, 14.4], [7.4, 9.6], [11, 13], [13.4, 10.8], [17.2, 14.2]])}</g>
      <circle cx="13.4" cy="7.2" r="1.4" fill="currentColor" stroke="none" />
    </>
  ),
};

export const iconNames = Object.keys(iconShapes);

/** One Laniakea UI icon at the given size, in the current text colour. */
export function VIcon({name, size = 16, className, style}) {
  const shape = iconShapes[name];
  if (!shape) return null;
  return (
    <svg
      className={className}
      style={style}
      width={size}
      height={size}
      viewBox="0 0 20 20"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.35"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true">
      {shape}
    </svg>
  );
}
