// Runs a live copy of a sample menu. `draw(ui)` works like the C# samples: it is
// called for every frame, draws everything from the current state, and asks
// ui.button / ui.slider whether the user did something. The picture is a <canvas>;
// each button and slider is also a real, invisible HTML element on top of it, so
// the menu works with the keyboard and a screen reader too.
import React, {useCallback, useEffect, useRef, useState} from 'react';
import clsx from 'clsx';
import {Root, Button, VIcon, useFitZoom, useHotkey, laniakeaStyles as s} from '../Laniakea';
import {SampleFiles} from '../SampleSource';
import {Painter, rect} from './painter';
import d from './styles.module.css';

const SHARPNESS = 2; // canvas pixels per CSS pixel

const place = ({x, y, w, h}) => ({left: x, top: y, width: w, height: h});

function Widget({widget, send}) {
  const {id, kind, label, area, pressed, value, min, max, step, disabled} = widget;
  const hover = {onPointerEnter: () => send({over: id}), onPointerLeave: () => send({over: null})};
  if (kind === 'slider')
    return (
      <span className={d.hit} style={place(area)} {...hover}>
        <input type="range" aria-label={label} {...{min, max, step, value, disabled}} onChange={(e) => send({id, value: Number(e.target.value)})} />
      </span>
    );
  if (kind === 'search')
    return (
      <input className={d.search} style={place(area)} placeholder={label} aria-label={label} value={value} onChange={(e) => send({id, value: e.target.value})} />
    );
  return (
    <button type="button" className={d.hit} style={place(area)} aria-label={label} title={widget.tip} aria-pressed={pressed} disabled={disabled}
      onClick={() => send({id, value: true})} {...hover} />
  );
}

/**
 * `pages`: [{name, sources}]. `makeState()` gives {page, ...}; `draw(ui)` draws into
 * `width` x `height` with the text styles in `fonts` and the `pictures` ({name: url}).
 */
export function LiveMenu({pages, makeState, draw, fonts, pictures, width, height, label}) {
  const canvas = useRef(null);
  const box = useRef(null);
  const run = useRef(null);
  if (!run.current) run.current = {state: makeState(), anims: {}, events: {}, pictures: {}, over: null, frame: 0};
  const [open, setOpen] = useState(true);
  const [page, setPage] = useState(pages[0].name);
  const [overlay, setOverlay] = useState({widgets: [], icons: [], said: ''});
  const zoom = useFitZoom(box, width);
  useHotkey('Insert', () => setOpen((o) => !o));

  const render = useCallback(() => {
    const r = run.current;
    r.frame = 0;
    const ctx = canvas.current?.getContext('2d');
    if (!ctx) return;
    const now = performance.now();
    const passed = Math.min(0.05, (now - (r.last ?? now)) / 1000);
    r.last = now;
    ctx.setTransform(SHARPNESS, 0, 0, SHARPNESS, 0, 0);
    ctx.clearRect(0, 0, width, height);

    let again = false;
    const widgets = [];
    const icons = [];
    const calm = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    const take = (id) => {
      const value = r.events[id];
      delete r.events[id];
      return value;
    };
    const ui = {
      state: r.state,
      p: new Painter(ctx, fonts, icons),
      pictures: r.pictures, // each one is missing until it has loaded
      calm,
      now,
      /** Asks for another frame: something moves by itself. */
      keepDrawing: () => {
        again = true;
      },
      /** Anim.Toward: a value that follows `target`. */
      toward: (id, target, still) => {
        const at = r.anims[id] ?? target;
        const next = still || calm || Math.abs(target - at) < 0.002 ? target : at + (target - at) * Math.min(1, passed * 14);
        r.anims[id] = next;
        if (next !== target) again = true;
        return next;
      },
      button: (area, id, text = id, more = {}) => {
        widgets.push({kind: 'button', id, label: text, area, ...more});
        return {clicked: !more.disabled && take(id) === true, hovered: !more.disabled && r.over === id};
      },
      slider: (area, id, text, value, min, max, step = 1, disabled = false) => {
        const set = take(id);
        const now = set === undefined || disabled ? value : set;
        widgets.push({kind: 'slider', id, label: text, area, value: now, min, max, step, disabled});
        return {value: now, hovered: !disabled && r.over === id};
      },
      search: (area, id, text, value) => {
        const typed = take(id);
        widgets.push({kind: 'search', id, label: text, area, value: typed ?? value});
        return typed ?? value;
      },
      /** The key pressed while state.capturing is set. */
      key: () => take('key'),
      close: () => setOpen(false),
      say: (text) => {
        r.said = text;
        clearTimeout(r.quiet);
        r.quiet = setTimeout(() => {
          r.said = '';
          r.ask?.();
        }, 2500);
      },
    };
    const before = JSON.stringify(r.state);
    draw(ui);
    // A click changes the state halfway through a frame: draw once more with all of it.
    if (JSON.stringify(r.state) !== before) again = true;

    setPage(r.state.page);
    const next = {widgets, icons, said: r.said ?? ''};
    const key = JSON.stringify(next);
    if (key !== r.key) {
      r.key = key;
      setOverlay(next);
    }
    if (again && r.visible) r.ask();
  }, [draw, fonts, width, height]);

  useEffect(() => {
    const r = run.current;
    r.ask = () => {
      if (!r.frame) r.frame = requestAnimationFrame(render);
    };
    r.key = null;
    r.ask();
    document.fonts?.load("16px 'Laniakea Inter'").then(() => r.ask());
    // Nothing moves while the menu is scrolled out of view.
    const seen = new IntersectionObserver(([entry]) => {
      r.visible = entry.isIntersecting;
      if (r.visible) r.ask();
    });
    if (box.current) seen.observe(box.current);
    return () => {
      seen.disconnect();
      clearTimeout(r.quiet);
      cancelAnimationFrame(r.frame);
      r.frame = 0;
    };
  }, [render, open]);

  useEffect(() => {
    Object.entries(pictures).forEach(([name, url]) => {
      const picture = new Image();
      picture.onload = () => {
        run.current.pictures[name] = picture;
        run.current.ask();
      };
      picture.src = url;
    });
  }, [pictures]);

  // A key setting that waits for a key gets it before the page does.
  useEffect(() => {
    const down = (e) => {
      if (!run.current.state.capturing) return;
      e.preventDefault();
      run.current.events.key = e.key === ' ' ? 'Space' : e.key;
      run.current.ask();
    };
    window.addEventListener('keydown', down, true);
    return () => window.removeEventListener('keydown', down, true);
  }, []);

  const send = ({id, value, over}) => {
    const r = run.current;
    if (over !== undefined) r.over = over;
    if (id !== undefined) r.events[id] = value;
    r.ask();
  };

  return (
    <>
      <Root className={clsx(s.gameBackdrop, d.backdrop)}>
        <div ref={box}>
          {open ? (
            <div className={d.stage} role="group" aria-label={label} style={{width, height, zoom}}>
              <canvas ref={canvas} width={width * SHARPNESS} height={height * SHARPNESS} style={{width, height}} aria-hidden="true" />
              {overlay.icons.map((icon, i) => (
                <VIcon key={i} name={icon.name} size={icon.size} className={d.icon} style={{left: icon.x, top: icon.y, color: icon.colour}} />
              ))}
              {overlay.widgets.map((widget) => (
                <Widget key={widget.id} widget={widget} send={send} />
              ))}
              <div className={clsx(d.notice, overlay.said && d.noticeOn)} role="status">
                {overlay.said}
              </div>
            </div>
          ) : (
            <div className={s.closed}>
              <span>The menu is closed.</span>
              <Button kind="accent" onClick={() => setOpen(true)}>
                Open menu (Insert)
              </Button>
            </div>
          )}
        </div>
      </Root>
      <div className={s.pageCode}>
        <SampleFiles page={page} sources={pages.find((p) => p.name === page).sources} />
      </div>
    </>
  );
}

/** "Saved settings.json" and Reset, which asks once more: Laniakea UI draws it under every attribute page. */
export function drawFooter(ui, theme, x, right, y, file, reset) {
  const {p, state} = ui;
  p.text('caption', rect(x, y - 12, 60, 24), 'Saved', theme.ink3);
  p.text('caption', rect(x + p.measure('caption', 'Saved ') + 4, y - 12, 200, 24), file, theme.ink2);
  const button = rect(right - 64, y - 13, 64, 26);
  const armed = state.resetPage === state.page;
  const {clicked, hovered} = ui.button(button, 'reset', armed ? 'Confirm' : 'Reset');
  if (hovered) p.fill(button, theme.hover, 8);
  p.border(button, armed ? theme.danger : theme.line2, 8);
  p.text('caption', button, armed ? 'Confirm' : 'Reset', armed ? theme.danger : theme.ink, 'center');
  if (!clicked) return;
  if (armed) reset();
  state.resetPage = armed ? null : state.page;
}
