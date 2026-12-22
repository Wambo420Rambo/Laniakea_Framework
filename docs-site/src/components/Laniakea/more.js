// More copies of Laniakea UI controls, for the Showcase: number box, range slider,
// text, text area, text list, date, time, progress, label, separator,
// zone picker, list editor. Same tokens and sizes as the core set.
import React, {useEffect, useRef, useState} from 'react';
import clsx from 'clsx';
import s from './styles.module.css';
import {VIcon} from './icons';
import {formatNumber} from './index';

export function NumberBox({value, onChange, min = -Infinity, max = Infinity, step = 1, suffix = ''}) {
  const [text, setText] = useState(null);
  const clamp = (v) => Math.min(max, Math.max(min, v));
  return (
    <span className={s.number}>
      <button type="button" onClick={() => onChange(clamp(value - step))} aria-label="Less">
        −
      </button>
      <input
        value={text ?? `${value}${suffix}`}
        onFocus={() => setText(String(value))}
        onChange={(e) => setText(e.target.value)}
        onBlur={() => {
          const v = parseFloat(text);
          if (Number.isFinite(v)) onChange(clamp(v));
          setText(null);
        }}
        onKeyDown={(e) => e.key === 'Enter' && e.currentTarget.blur()}
      />
      <button type="button" onClick={() => onChange(clamp(value + step))} aria-label="More">
        +
      </button>
    </span>
  );
}

/** [Slider] on a Vector2: two handles, X low and Y high. */
export function RangeSlider({value, onChange, min, max, step = 1, suffix = ''}) {
  const track = useRef(null);
  const [drag, setDrag] = useState(null);
  const toValue = (clientX) => {
    const r = track.current.getBoundingClientRect();
    const t = Math.min(1, Math.max(0, (clientX - r.left) / r.width));
    return Math.round((min + t * (max - min)) / step) * step;
  };
  useEffect(() => {
    if (drag === null) return undefined;
    const move = (e) => {
      const v = toValue(e.clientX);
      onChange(drag === 0 ? [Math.min(v, value[1]), value[1]] : [value[0], Math.max(v, value[0])]);
    };
    const up = () => setDrag(null);
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', up);
    return () => {
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', up);
    };
  });
  const p = (v) => ((v - min) / (max - min)) * 100;
  return (
    <span className={clsx(s.slider, drag !== null && s.dragging)}>
      <span
        ref={track}
        className={s.track}
        style={{width: 92}}
        onPointerDown={(e) => {
          const v = toValue(e.clientX);
          const which = Math.abs(v - value[0]) <= Math.abs(v - value[1]) ? 0 : 1;
          setDrag(which);
          onChange(which === 0 ? [Math.min(v, value[1]), value[1]] : [value[0], Math.max(v, value[0])]);
        }}>
        <span className={s.rail} />
        <span className={s.fill} style={{left: `${p(value[0])}%`, width: `${p(value[1]) - p(value[0])}%`}} />
        <span className={s.thumb} style={{left: `${p(value[0])}%`}} />
        <span className={s.thumb} style={{left: `${p(value[1])}%`}} />
      </span>
      <span className={s.sliderValue} style={{width: 70}}>
        {value[0]}–{value[1]}
        {suffix}
      </span>
    </span>
  );
}

export function TextBox({value, onChange, placeholder, maxLength = 32}) {
  return <input className={s.field} value={value} placeholder={placeholder} maxLength={maxLength} onChange={(e) => onChange(e.target.value)} />;
}

export function TextArea({value, onChange, placeholder}) {
  return <textarea className={clsx(s.field, s.textArea)} value={value} placeholder={placeholder} onChange={(e) => onChange(e.target.value)} />;
}

export function TextList({value, onChange, placeholder = 'Add…', maxItems = 20}) {
  const [text, setText] = useState('');
  const add = () => {
    const t = text.trim();
    if (t && !value.includes(t) && value.length < maxItems) onChange([...value, t]);
    setText('');
  };
  return (
    <span style={{display: 'flex', flexDirection: 'column', gap: 6}}>
      <span className={s.chips}>
        {value.map((v) => (
          <span key={v} className={s.chip}>
            {v}
            <button type="button" onClick={() => onChange(value.filter((x) => x !== v))} aria-label={`Remove ${v}`}>
              ✕
            </button>
          </span>
        ))}
      </span>
      <input className={s.field} value={text} placeholder={placeholder} onChange={(e) => setText(e.target.value)} onKeyDown={(e) => e.key === 'Enter' && add()} onBlur={add} />
    </span>
  );
}

const months = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];

/** [Date] on a DateOnly: a calendar popup. value is "YYYY-MM-DD". */
export function DatePicker({value, onChange}) {
  const [open, setOpen] = useState(false);
  const [y, m, d] = value.split('-').map(Number);
  const [view, setView] = useState([y, m - 1]);
  const ref = useRef(null);
  useEffect(() => {
    if (!open) return undefined;
    const close = (e) => ref.current && !ref.current.contains(e.target) && setOpen(false);
    window.addEventListener('mousedown', close);
    return () => window.removeEventListener('mousedown', close);
  }, [open]);
  const first = (new Date(view[0], view[1], 1).getDay() + 6) % 7;
  const days = new Date(view[0], view[1] + 1, 0).getDate();
  const shift = (n) => setView(([yy, mm]) => [yy + Math.floor((mm + n) / 12), (mm + n + 12) % 12]);
  const pad = (n) => String(n).padStart(2, '0');
  return (
    <span ref={ref} className={clsx(s.dropdown, open && s.dropOpen)}>
      <button type="button" className={s.dropButton} onClick={() => setOpen(!open)}>
        <span>{`${pad(d)}.${pad(m)}.${y}`}</span>
        <VIcon name="ChevronDown" size={10} className={s.chevron} />
      </button>
      {open && (
        <div className={s.calendar}>
          <div className={s.calHead}>
            <button type="button" onClick={() => shift(-1)}>
              ‹
            </button>
            {months[view[1]]} {view[0]}
            <button type="button" onClick={() => shift(1)}>
              ›
            </button>
          </div>
          <div className={s.calGrid}>
            {['Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa', 'Su'].map((w) => (
              <span key={w} className={s.calDow}>
                {w}
              </span>
            ))}
            {Array.from({length: first}, (_, i) => (
              <span key={`e${i}`} />
            ))}
            {Array.from({length: days}, (_, i) => {
              const on = view[0] === y && view[1] === m - 1 && i + 1 === d;
              return (
                <span
                  key={i}
                  className={clsx(s.calDay, on && s.calDayOn)}
                  onClick={() => {
                    onChange(`${view[0]}-${pad(view[1] + 1)}-${pad(i + 1)}`);
                    setOpen(false);
                  }}>
                  {i + 1}
                </span>
              );
            })}
          </div>
        </div>
      )}
    </span>
  );
}

/** [Time] on a TimeOnly: hours and minutes, typed or stepped. value is "HH:MM". */
export function TimePicker({value, onChange}) {
  const [h, m] = value.split(':').map(Number);
  const pad = (n) => String(n).padStart(2, '0');
  const set = (hh, mm) => onChange(`${pad((hh + 24) % 24)}:${pad((mm + 60) % 60)}`);
  return (
    <span className={s.number} style={{width: 158}}>
      <button type="button" onClick={() => set(h, m - 5)} aria-label="Earlier">
        −
      </button>
      <input value={value} onChange={(e) => /^\d{1,2}:\d{2}$/.test(e.target.value) && onChange(e.target.value)} readOnly={false} />
      <button type="button" onClick={() => set(h, m + 5)} aria-label="Later">
        +
      </button>
    </span>
  );
}

export function Progress({value, min = 0, max = 100, format = '0', suffix = ''}) {
  const t = Math.min(1, Math.max(0, (value - min) / (max - min)));
  return (
    <span className={s.progress}>
      <span className={s.progressTrack}>
        <span className={s.progressFill} style={{width: `${t * 100}%`, display: 'block'}} />
      </span>
      <span className={s.labelValue}>{formatNumber(value, format, suffix)}</span>
    </span>
  );
}

export function Label({children, accent}) {
  return <span className={clsx(s.labelValue, accent && s.labelAccent)}>{children}</span>;
}

export function Separator({children}) {
  return children ? <div className={s.separator}>{children}</div> : <div className={s.separatorPlain} />;
}

/**
 * [ZonePicker] on a Zone, drawn like src/Laniakea/ZonePicker: the card's heading
 * and the picked zone, a framed body to click, the list of zones and a hint.
 * Put it in a <Card> without a title; it fills the card.
 */
export function ZonePicker({value, onChange, heading = 'Aim point', zones = ['Head', 'Neck', 'Chest', 'Stomach', 'Arms', 'Legs']}) {
  const on = (zone) => value === zone;
  const part = (zone, el, key) =>
    zones.includes(zone)
      ? React.cloneElement(el, {
          key,
          onClick: () => onChange(zone),
          style: {cursor: 'pointer'},
          fill: on(zone) ? 'rgba(124, 107, 255, 0.32)' : '#24242d',
          stroke: on(zone) ? 'var(--v-accent2)' : 'rgba(255, 255, 255, 0.16)',
          strokeWidth: on(zone) ? 1.4 : 1,
        })
      : React.cloneElement(el, {key, fill: '#24242d', stroke: 'rgba(255, 255, 255, 0.16)', strokeWidth: 1});
  const corner = (style) => <span className={s.zoneCorner} style={style} />;
  return (
    <div>
      <div className={s.cardHeader} style={{margin: '0 0 4px', height: 17, textTransform: 'uppercase'}}>{heading}</div>
      <div className={s.zoneValue} style={{margin: '0 0 14px'}}>{value}</div>
      <div className={s.zonePicker}>
        <div className={s.zoneFrame}>
          {corner({left: 8, top: 8, borderLeftWidth: 1.5, borderTopWidth: 1.5})}
          {corner({right: 8, top: 8, borderRightWidth: 1.5, borderTopWidth: 1.5})}
          {corner({left: 8, bottom: 8, borderLeftWidth: 1.5, borderBottomWidth: 1.5})}
          {corner({right: 8, bottom: 8, borderRightWidth: 1.5, borderBottomWidth: 1.5})}
          <svg viewBox="0 0 140 300" width="140" height="330" preserveAspectRatio="none" style={{position: 'absolute', left: 0, top: 14}}>
            <ellipse cx="70" cy="282" rx="34" ry="5" fill="rgba(0,0,0,0.45)" />
            {part('Legs', <path d="M45 172 H68 L66 274 Q60 280 50 278 L47 270 Z M72 172 H95 L93 270 L90 278 Q80 280 74 274 Z" />, 'legs')}
            {part('Arms', <path d="M36 66 Q28 68 27 80 L20 150 Q19 160 24 162 Q30 163 31 154 L38 92 Z M104 66 Q112 68 113 80 L120 150 Q121 160 116 162 Q110 163 109 154 L102 92 Z" />, 'arms')}
            {part('Stomach', <path d="M41 118 H99 L97 166 Q86 174 70 174 Q54 174 43 166 Z" />, 'stomach')}
            {part('Chest', <path d="M44 62 Q38 64 38 72 L41 118 H99 L102 72 Q102 64 96 62 Z" />, 'chest')}
            {part('Neck', <rect x="62" y="52" width="16" height="12" rx="3" />, 'neck')}
            {part('Head', <ellipse cx="70" cy="34" rx="15" ry="19" />, 'head')}
            {on('Head') && (
              <g stroke="var(--v-accent2)" strokeWidth="1.2" fill="none">
                <path d="M63 27 V24 H66 M74 24 H77 V27 M63 41 V44 H66 M74 44 H77 V41" />
                <circle cx="70" cy="34" r="1" fill="var(--v-accent2)" />
              </g>
            )}
          </svg>
        </div>
        <div className={s.zoneList}>
          {zones.map((z) => (
            <button type="button" key={z} className={clsx(s.zone, on(z) && s.zoneOn)} onClick={() => onChange(z)}>
              {z}
            </button>
          ))}
        </div>
      </div>
      <div className={s.zoneHint}>Click a body part or a row</div>
    </div>
  );
}

/**
 * [ListOf(typeof(T))] on a List<T>: add, remove, reorder and edit. A click on an
 * item opens its rows, and a new item starts open, as in ListControl.cs.
 * rows(item, set) draws them; set('x', 5) changes one member.
 */
export function ListEditor({items, onChange, titleOf, make, rows, max = 8}) {
  const [open, setOpen] = useState([]);
  const flip = (id) => setOpen((o) => (o.includes(id) ? o.filter((x) => x !== id) : [...o, id]));
  const add = () => {
    const item = make();
    setOpen((o) => [...o, item.id]);
    onChange([...items, item]);
  };
  const move = (i, d) => {
    const next = [...items];
    [next[i], next[i + d]] = [next[i + d], next[i]];
    onChange(next);
  };
  return (
    <div>
      {items.map((it, i) => (
        <React.Fragment key={it.id}>
        <div className={s.listItem}>
          <VIcon name="Move" size={14} style={{color: 'var(--v-ink3)'}} />
          <button type="button" className={s.listOpen} aria-expanded={open.includes(it.id)} title="Click to edit" onClick={() => flip(it.id)}>
            <span className={s.listTitle}>{titleOf(it) || `Item ${i + 1}`}</span>
            <VIcon name={open.includes(it.id) ? 'ChevronUp' : 'ChevronDown'} size={12} />
          </button>
          <button type="button" className={s.iconBtn} disabled={i === 0} onClick={() => move(i, -1)} aria-label="Up" title="Move up">
            ↑
          </button>
          <button type="button" className={s.iconBtn} disabled={i === items.length - 1} onClick={() => move(i, 1)} aria-label="Down" title="Move down">
            ↓
          </button>
          <button type="button" className={s.iconBtn} onClick={() => onChange(items.filter((x) => x !== it))} aria-label="Remove">
            ✕
          </button>
        </div>
        {open.includes(it.id) && (
          <div className={s.optionsBlock} style={{marginBottom: 6}}>
            {rows(it, (key, value) => onChange(items.map((x) => (x.id === it.id ? {...x, [key]: value} : x))))}
          </div>
        )}
        </React.Fragment>
      ))}
      <button type="button" className={s.vbutton} style={{width: '100%', marginTop: 4}} disabled={items.length >= max} onClick={add}>
        + Add {items.length >= max ? `(max ${max})` : ''}
      </button>
    </div>
  );
}
