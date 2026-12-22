// Small React copies of Laniakea UI's built-in controls, for the "Live demo" parts of
// the docs. They follow the default dark theme and the sizes in Theme.cs; they
// are an illustration, not the real ImGui renderer.
import React, {useEffect, useRef, useState} from 'react';
import clsx from 'clsx';
import s from './styles.module.css';
import {VIcon} from './icons';

export {s as laniakeaStyles};

// ---------------------------------------------------------------- layout

export function Root({className, children, ...rest}) {
  return (
    <div className={clsx(s.root, className)} {...rest}>
      {children}
    </div>
  );
}

/** The dark area a demo sits on. */
export function Stage({children, style}) {
  return (
    <Root className={s.stage} style={style}>
      {children}
    </Root>
  );
}

export {VIcon, iconNames} from './icons';

/** A Laniakea UI icon by enum name ("Aim", "Eye") or lower-case alias ("eye"). */
export function Icon({name, className, size = 16}) {
  const key = name ? name[0].toUpperCase() + name.slice(1) : 'Bolt';
  return <VIcon name={key} size={size} className={className} />;
}

export function Card({title, icon = 'crosshair', children, width, collapsible = true, collapsed: startCollapsed = false, right}) {
  const [collapsed, setCollapsed] = useState(startCollapsed);
  return (
    <div className={s.card} style={width ? {width} : undefined}>
      {title && (
        <div className={s.cardHeader}>
          {icon && <Icon name={icon} className={s.cardIcon} size={14} />}
          <span style={{textTransform: 'uppercase'}}>{title}</span>
          {right}
          {collapsible && (
            <button type="button" className={s.cardCollapse} onClick={() => setCollapsed(!collapsed)} aria-label={collapsed ? 'Unfold' : 'Fold'}>
              <VIcon name={collapsed ? 'ChevronDown' : 'ChevronUp'} size={14} />
            </button>
          )}
        </div>
      )}
      {!title && <div style={{height: 14}} />}
      {!collapsed && children}
      <div style={{height: collapsed ? 6 : 0}} />
    </div>
  );
}

export function Row({label, description, disabled, children, tall, cog, cogOpen, onCog}) {
  return (
    <div className={clsx(s.row, disabled && s.rowDisabled, tall && s.rowTall)}>
      <span className={clsx(s.label, description && s.labelHelp)} title={description}>
        {label}
        {cog && (
          <button type="button" className={clsx(s.cog, cogOpen && s.cogOn)} onClick={onCog} aria-label="Options">
            <VIcon name="Gear" size={13} />
          </button>
        )}
      </span>
      <span className={s.control}>{children}</span>
    </div>
  );
}

// ---------------------------------------------------------------- controls

export function Toggle({value, onChange, hotkey}) {
  return (
    <>
      {hotkey && <span className={s.keyChip}>{hotkey}</span>}
      <button
        type="button"
        role="switch"
        aria-checked={value}
        className={clsx(s.toggle, value && s.toggleOn)}
        onMouseDown={() => onChange(!value)}>
        <span className={s.knob} />
      </button>
    </>
  );
}

/** Formats like a small subset of .NET custom number formats: "0", "0.0", "0°", "0%". */
export function formatNumber(value, format, suffix = '') {
  if (!format) return `${Number.isInteger(value) ? value : value.toFixed(2)}${suffix}`;
  const percent = format.includes('%');
  const v = percent ? value * 100 : value;
  const m = format.match(/0(?:\.(0+))?/);
  const decimals = m && m[1] ? m[1].length : 0;
  const text = v.toFixed(decimals);
  return format.replace(/0(?:\.0+)?/, text) + suffix;
}

export function Slider({value, onChange, min, max, step = 0, format, suffix = '', integer = false}) {
  const track = useRef(null);
  const [dragging, setDragging] = useState(false);

  const fromX = (clientX) => {
    const r = track.current.getBoundingClientRect();
    let t = Math.min(1, Math.max(0, (clientX - r.left) / r.width));
    let v = min + t * (max - min);
    const snap = step > 0 ? step : integer ? 1 : 0;
    if (snap > 0) v = Math.round(v / snap) * snap;
    v = Math.min(max, Math.max(min, v));
    onChange(Number(v.toFixed(6)));
  };

  useEffect(() => {
    if (!dragging) return undefined;
    const move = (e) => fromX(e.clientX);
    const up = () => setDragging(false);
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', up);
    return () => {
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', up);
    };
  });

  const t = (value - min) / (max - min);
  return (
    <span className={clsx(s.slider, dragging && s.dragging)}>
      <span
        ref={track}
        className={s.track}
        onPointerDown={(e) => {
          setDragging(true);
          fromX(e.clientX);
        }}>
        <span className={s.rail} />
        <span className={s.fill} style={{width: `${t * 100}%`}} />
        <span className={s.thumb} style={{left: `${t * 100}%`}} />
      </span>
      <span className={s.sliderValue}>{formatNumber(value, format, suffix)}</span>
    </span>
  );
}

export function Dropdown({options, value, onChange, multi = false}) {
  const [open, setOpen] = useState(false);
  const ref = useRef(null);
  useEffect(() => {
    if (!open) return undefined;
    const close = (e) => ref.current && !ref.current.contains(e.target) && setOpen(false);
    window.addEventListener('mousedown', close);
    return () => window.removeEventListener('mousedown', close);
  }, [open]);

  const text = multi
    ? (() => {
        const picked = options.filter((_, i) => value.includes(i));
        if (picked.length === 0) return 'None';
        return picked.length > 2 ? `${picked.slice(0, 2).join(', ')} +${picked.length - 2}` : picked.join(', ');
      })()
    : options[value];

  return (
    <span ref={ref} className={clsx(s.dropdown, open && s.dropOpen)}>
      <button type="button" className={s.dropButton} onClick={() => setOpen(!open)}>
        <span style={{overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap'}}>{text}</span>
        <svg className={s.chevron} viewBox="0 0 10 10" fill="none" stroke="currentColor" strokeWidth="1.5">
          <path d="M2 3.5l3 3 3-3" />
        </svg>
      </button>
      {open && (
        <div className={s.dropList}>
          {options.map((o, i) => {
            const selected = multi ? value.includes(i) : value === i;
            return (
              <div
                key={o}
                className={clsx(s.option, selected && s.optionSelected)}
                onClick={() => {
                  if (multi) onChange(selected ? value.filter((x) => x !== i) : [...value, i].sort());
                  else {
                    onChange(i);
                    setOpen(false);
                  }
                }}>
                {multi && <span className={clsx(s.check, selected && s.checkOn)}>{selected ? '✓' : ''}</span>}
                {o}
              </div>
            );
          })}
        </div>
      )}
    </span>
  );
}

const keyNames = {' ': 'Space', Control: 'Ctrl', Escape: 'Esc', ArrowUp: 'Up', ArrowDown: 'Down', ArrowLeft: 'Left', ArrowRight: 'Right'};
const mouseNames = {0: 'Mouse 1', 1: 'Mouse 3', 2: 'Mouse 2', 3: 'Mouse 4', 4: 'Mouse 5'};

/** [Keybind]: click, then press a key or mouse button. Right-click cycles the mode. */
export function Keybind({value, onChange, mode, onModeChange}) {
  const [capturing, setCapturing] = useState(false);
  useEffect(() => {
    if (!capturing) return undefined;
    const key = (e) => {
      e.preventDefault();
      e.stopPropagation();
      // Like KeybindControl: Esc cancels, Backspace clears the key (None).
      if (e.key !== 'Escape') onChange(e.key === 'Backspace' ? 'None' : keyNames[e.key] ?? (e.key.length === 1 ? e.key.toUpperCase() : e.key));
      setCapturing(false);
    };
    const mouse = (e) => {
      if (e.button === 0) return; // the first click starts capture; ignore it
      e.preventDefault();
      onChange(mouseNames[e.button] ?? `Mouse ${e.button + 1}`);
      setCapturing(false);
    };
    const t = setTimeout(() => {
      window.addEventListener('keydown', key, true);
      window.addEventListener('mousedown', mouse, true);
    }, 0);
    return () => {
      clearTimeout(t);
      window.removeEventListener('keydown', key, true);
      window.removeEventListener('mousedown', mouse, true);
    };
  }, [capturing, onChange]);
  const modes = ['Hold', 'Toggle', 'Always', 'Off'];
  const key = (
    <button
      type="button"
      className={clsx(s.bind, capturing && s.bindCapturing)}
      style={mode ? undefined : {width: 158}}
      onClick={() => setCapturing(true)}
      title="Click and press a key. Esc cancels, Backspace or a right-click clears it."
      onContextMenu={(e) => {
        e.preventDefault();
        onChange('None');
      }}>
      {capturing ? 'press a key.' : value}
    </button>
  );
  if (!mode) return key;
  return (
    <span className={s.bindPair}>
      {key}
      <button
        type="button"
        className={s.bindModeBox}
        onClick={() => onModeChange && onModeChange(modes[(modes.indexOf(mode) + 1) % modes.length])}
        title="Click to change the mode">
        <span className={s.bindDot} />
        <span style={{flex: 1, textAlign: 'center'}}>{mode}</span>
      </button>
    </span>
  );
}

export const palette = ['#ff5c6c', '#ff9f43', '#ffd166', '#4fd6a4', '#33aaff', '#7c6bff', '#b4a8ff', '#ff6bd6', '#ececf2', '#9a9aa8', '#23232d', '#0c0c10'];

/** [Color]: a swatch that opens a small palette. */
export function ColorPicker({value, onChange}) {
  const [open, setOpen] = useState(false);
  const ref = useRef(null);
  useEffect(() => {
    if (!open) return undefined;
    const close = (e) => ref.current && !ref.current.contains(e.target) && setOpen(false);
    window.addEventListener('mousedown', close);
    return () => window.removeEventListener('mousedown', close);
  }, [open]);
  return (
    <span ref={ref} className={s.swatchWrap}>
      <button type="button" className={clsx(s.swatchButton, open && s.swatchButtonOpen)} onClick={() => setOpen(!open)} aria-label="Pick a colour">
        <span className={s.swatchChip} style={{background: value}} />
      </button>
      <span className={s.hexField}>{value.toUpperCase()}</span>
      {open && (
        <span className={s.palette}>
          {palette.map((c) => (
            <span
              key={c}
              className={clsx(s.paletteDot, c === value && s.paletteDotOn)}
              style={{background: c}}
              onClick={() => {
                onChange(c);
                setOpen(false);
              }}
            />
          ))}
        </span>
      )}
    </span>
  );
}

/** [Button]: Plain, Accent or Danger. */
export function Button({children, onClick, kind = 'plain', disabled}) {
  return (
    <button type="button" className={clsx(s.vbutton, kind === 'accent' && s.vbuttonAccent, kind === 'danger' && s.vbuttonDanger, kind === 'success' && s.vbuttonSuccess)} onClick={onClick} disabled={disabled}>
      {children}
    </button>
  );
}

// ---------------------------------------------------------------- helpers

/** Shows the C# field values a demo is bound to, flashing the one that changed. */
export function Readout({title = 'Settings', values}) {
  const last = useRef(values);
  const [changed, setChanged] = useState(null);
  useEffect(() => {
    const key = Object.keys(values).find((k) => JSON.stringify(values[k]) !== JSON.stringify(last.current[k]));
    last.current = values;
    if (key) {
      setChanged({key, n: Date.now()});
    }
  }, [values]);
  return (
    <div className={s.readout}>
      <div className={s.readoutTitle}>{title}</div>
      {Object.entries(values).map(([k, v]) => (
        <div key={changed?.key === k ? `${k}-${changed.n}` : k} className={clsx(s.readoutLine, changed?.key === k && s.flash)}>
          <span className={s.readoutName}>{k}</span> = <span className={s.readoutValue}>{typeof v === 'string' ? v : JSON.stringify(v)}</span>;
        </div>
      ))}
    </div>
  );
}

/** A short-lived notification in the corner of the stage, like Laniakea UI's notices. */
export function useNotice() {
  const [notice, setNotice] = useState(null);
  useEffect(() => {
    if (!notice) return undefined;
    const t = setTimeout(() => setNotice(null), 1800);
    return () => clearTimeout(t);
  }, [notice]);
  const view = notice ? <div key={notice.n} className={s.notice}>{notice.text}</div> : null;
  return [view, (text) => setNotice({text, n: Date.now()})];
}

/** Calls fn when key (a KeyboardEvent.key such as "F1") is pressed while the page has focus. */
export function useHotkey(key, fn) {
  const ref = useRef(fn);
  ref.current = fn;
  useEffect(() => {
    if (!key) return undefined;
    const down = (e) => {
      if (e.key === key && !(e.target instanceof HTMLInputElement)) {
        e.preventDefault();
        ref.current();
      }
    };
    window.addEventListener('keydown', down);
    return () => window.removeEventListener('keydown', down);
  }, [key]);
}

// ---------------------------------------------------------------- mini window

/** A small copy of the Laniakea UI menu window: sidebar, top bar and a workspace for cards. */
/** The brand mark: a diamond in Accent2 with a hole, as Sidebar.DrawBrand draws it. */
export function BrandMark() {
  return (
    <svg width="14" height="14" viewBox="0 0 14 14" style={{marginRight: 8, flexShrink: 0}} aria-hidden="true">
      <path d="M7 0 L14 7 L7 14 L0 7 Z" fill="var(--v-accent2)" />
      <path d="M7 4 L10 7 L7 10 L4 7 Z" fill="var(--v-sidebar)" />
    </svg>
  );
}

/**
 * The menu window at its real size (800 × 560): sidebar with brand, search,
 * page groups, Exit app and the profile card; top bar with breadcrumb, title and
 * close; the workspace; the footer.
 */
export function Window({groups, active, crumb, title, children, onSelect, brand = 'LANIAKEA UI', footer = true, profile = false, tabs, tab, onTab}) {
  const [crumbGroup, crumbPage] = String(crumb ?? '').split('/').map((x) => x.trim());
  const box = useRef(null);
  const zoom = useFitZoom(box, 800);
  return (
    <div ref={box} style={{width: '100%', maxWidth: 800}}>
    <Root className={s.window} style={{width: 800, maxWidth: 'none', zoom}}>
      <div className={s.side}>
        <div className={s.brand}>
          <BrandMark />
          {brand}
        </div>
        <div className={s.search}>
          <VIcon name="Search" size={14} style={{color: 'var(--v-ink3)'}} />
          <span className={s.searchText}>Jump to...</span>
          <span className={s.kbd}>Ctrl K</span>
        </div>
        <div style={{flex: 1, minHeight: 0, overflow: 'hidden'}}>
          {groups.map((g, gi) => (
            <div key={g.name} style={{marginTop: gi === 0 ? 0 : 14}}>
              <div className={s.group} style={{marginTop: 0}}>{g.name.toUpperCase()}</div>
              {g.pages.map((p) => (
                <div
                  key={p.name}
                  className={clsx(s.nav, p.name === active && s.navActive)}
                  role={onSelect ? 'button' : undefined}
                  tabIndex={onSelect ? 0 : undefined}
                  style={onSelect ? {cursor: 'pointer'} : undefined}
                  onClick={onSelect ? () => onSelect(p.name) : undefined}
                  onKeyDown={onSelect ? (e) => (e.key === 'Enter' || e.key === ' ') && onSelect(p.name) : undefined}>
                  <Icon name={p.icon} size={18} />
                  {p.name}
                </div>
              ))}
            </div>
          ))}
        </div>
        <div style={{borderTop: '1px solid var(--v-line)', paddingTop: 8}}>
          <div className={s.unload}>
            <VIcon name="Power" size={14} />
            Exit app
            <span className={s.kbd}>END</span>
          </div>
          {profile && (<div className={s.profileCard}>
            <span className={s.avatar} style={{width: 40, height: 40, background: '#2a2450', fontSize: 13}}>OP</span>
            <span style={{display: 'flex', flexDirection: 'column', gap: 7}}>
              <span style={{fontSize: 'var(--v-body)'}}>operator</span>
              <span style={{fontSize: 'var(--v-caption)', fontWeight: 500, color: 'var(--v-ink2)'}}>local · session</span>
            </span>
          </div>)}
        </div>
      </div>
      <div className={s.main}>
        <div className={s.topBar} style={tabs ? {position: 'relative'} : undefined}>
          {tabs && (
            <div className={s.tabs}>
              {tabs.map((t) => (
                <button type="button" key={t} className={clsx(s.tab, t === tab && s.tabOn)} onClick={() => onTab && onTab(t)}>
                  {t}
                </button>
              ))}
            </div>
          )}
          <div className={s.crumb}>
            {crumbGroup && (
              <>
                {crumbGroup.toUpperCase()}
                <span style={{color: 'var(--v-line2)', margin: '0 8px'}}>/</span>
              </>
            )}
            {(crumbPage ?? title ?? '').toUpperCase()}
          </div>
          <div className={s.pageTitle}>{title}</div>
          <span className={s.closeBtn} aria-hidden="true">
            <svg width="10" height="10" viewBox="0 0 10 10" stroke="currentColor" strokeWidth="1.2">
              <path d="M1 1L9 9M9 1L1 9" />
            </svg>
          </span>
        </div>
        <div className={s.workspace}>{children}</div>
        {footer && (
          <div className={s.footer} style={{margin: '0 18px', padding: 0, borderTop: '1px solid var(--v-line)', width: 292}}>
            <span>
              Saved <b style={{marginLeft: 8}}>settings.json</b>
            </span>
            <span className={s.vbutton} style={{height: 26, display: 'inline-flex', alignItems: 'center'}}>
              Reset
            </span>
          </div>
        )}
      </div>
    </Root>
    </div>
  );
}

/**
 * The zoom that fits a fixed-size window into its container: 1 when it fits,
 * smaller on a narrow page, so the window keeps the real menu's proportions.
 */
export function useFitZoom(ref, width) {
  const [zoom, setZoom] = useState(1);
  useEffect(() => {
    if (!ref.current || typeof ResizeObserver === 'undefined') return undefined;
    const observer = new ResizeObserver(([entry]) => setZoom(Math.min(1, entry.contentRect.width / width)));
    observer.observe(ref.current);
    return () => observer.disconnect();
  }, [ref, width]);
  return zoom;
}
