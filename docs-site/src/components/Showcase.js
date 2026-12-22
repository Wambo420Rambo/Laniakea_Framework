// The Showcase: one working copy of a Laniakea UI app with every feature on a page
// of its own. The code under the window is the C# that builds the page shown.
import React, {useEffect, useMemo, useRef, useState} from 'react';
import clsx from 'clsx';
import CodeBlock from '@theme/CodeBlock';
import {Root, Card, Row, Toggle, Slider, Dropdown, Keybind, ColorPicker, Button, Icon, VIcon, iconNames, useHotkey, BrandMark, laniakeaStyles as s} from './Laniakea';
import {NumberBox, RangeSlider, TextBox, TextArea, TextList, DatePicker, TimePicker, Progress, Label, Separator, ZonePicker, ListEditor} from './Laniakea/more';
import code from './showcaseCode';

// ------------------------------------------------------------------ themes

const hexToRgb = (h) => [1, 3, 5].map((i) => parseInt(h.slice(i, i + 2), 16));
const mix = (h, t) => {
  const [r, g, b] = hexToRgb(h);
  const m = (c) => Math.round(c + (255 - c) * t);
  return `rgb(${m(r)},${m(g)},${m(b)})`;
};
const rgba = (h, a) => `rgba(${hexToRgb(h).join(',')},${a})`;
const accentVars = (a) => ({'--v-accent': a, '--v-accent2': mix(a, 0.45), '--v-accent-tint': rgba(a, 0.14), '--v-accent-line': rgba(a, 0.55), '--v-accent-glow': rgba(a, 0.22)});

// From src/Laniakea/Theming/ThemeLook.cs: accent and the base / sidebar / surface / surface-2 / surface-3 / popup surfaces.
export const presets = {
  Default: {accent: '#7c6bff', base: '#0c0c10', sidebar: '#101015', surface: '#141419', surface2: '#1b1b23', surface3: '#23232d', popup: '#17171f'},
  Midnight: {accent: '#5b8cff', base: '#0a0e18', sidebar: '#0e1322', surface: '#121a2b', surface2: '#18223a', surface3: '#1f2b47', popup: '#141c30'},
  Graphite: {accent: '#2ec4b6', base: '#111213', sidebar: '#151617', surface: '#1a1b1d', surface2: '#222326', surface3: '#2b2d31', popup: '#1c1d20'},
  Obsidian: {accent: '#ff4d5e', base: '#050506', sidebar: '#08080a', surface: '#0d0d10', surface2: '#141418', surface3: '#1b1b21', popup: '#101013'},
  Rose: {accent: '#ff7ab6', base: '#110c10', sidebar: '#161015', surface: '#1b1319', surface2: '#241a21', surface3: '#2e212a', popup: '#1e151b'},
};
export const themeVars = (p, accent) => ({
  '--v-base': p.base,
  '--v-sidebar': p.sidebar,
  '--v-surface': p.surface,
  '--v-surface2': p.surface2,
  '--v-surface3': p.surface3,
  '--v-popup': p.popup,
  ...accentVars(accent ?? p.accent),
});

// ------------------------------------------------------------------ pages

const pages = [
  {group: 'Controls', name: 'Basics', icon: 'Sliders',
    about: 'The value controls: switch, slider, range slider, number box and dropdowns.'},
  {group: 'Controls', name: 'Input', icon: 'Bolt',
    about: 'Controls you type or pick in: key, colour, date, time and text.'},
  {group: 'Controls', name: 'Display', icon: 'Monitor',
    about: 'Read-only rows (progress, label, separator), the volume slider and the button styles.'},
  {group: 'Layout', name: 'Rows & cards', icon: 'Layers',
    about: 'Not controls, but ways to arrange them: hide or lock a row, put rows behind a gear, use tabs, fold a card, use a second column.', tabs: ['Rows', 'Cards']},
  {group: 'Composites', name: 'Aim point', icon: 'Aim',
    about: '[ZonePicker]: click a body part to pick it.'},
  {group: 'Composites', name: 'Waypoints', icon: 'Globe',
    about: '[ListOf]: a list the user edits. Click a waypoint to change its name and position; the dots on the radar follow.'},
  {group: 'App', name: 'Panels & HUD', icon: 'Radar',
    about: 'What is drawn outside the menu: panels, the watermark and notifications.'},
  {group: 'App', name: 'Icons', icon: 'Picture',
    about: 'Every built-in icon. Click one to copy its name.'},
  {group: 'Settings', name: 'Profile', icon: 'User',
    about: '[Profile]: the user’s name, tagline and picture.'},
  {group: 'Settings', name: 'Theme', icon: 'Palette',
    about: 'The built-in Theme page.'},
  {group: 'Settings', name: 'Configs', icon: 'Folder',
    about: 'The built-in Configs page: saved configs and share codes.'},
];

const searchRows = [
  ['Toggle', 'Basics'], ['Slider', 'Basics'], ['Range slider', 'Basics'], ['Number', 'Basics'], ['Dropdown', 'Basics'], ['Enum dropdown', 'Basics'], ['Flags dropdown', 'Basics'],
  ['Keybind', 'Input'], ['Colour', 'Input'], ['Text', 'Input'], ['Text area', 'Input'], ['Text list', 'Input'], ['Date', 'Input'], ['Time', 'Input'],
  ['Progress', 'Display'], ['Label', 'Display'], ['Buttons', 'Display'], ['Volume', 'Display'], ['Separator', 'Display'],
  ['ShowIf', 'Rows & cards'], ['EnableIf', 'Rows & cards'], ['Gear menu', 'Rows & cards'], ['Tabs', 'Rows & cards'], ['Folded card', 'Rows & cards'], ['Second column', 'Rows & cards'],
  ['Zone picker', 'Aim point'], ['List editor', 'Waypoints'], ['Radar panel', 'Panels & HUD'], ['Notifications', 'Panels & HUD'], ['Watermark', 'Panels & HUD'],
  ['Icons', 'Icons'], ['Profile', 'Profile'], ['Theme', 'Theme'], ['Accent', 'Theme'], ['Configs', 'Configs'], ['Share code', 'Configs'],
];

// ------------------------------------------------------------- share codes

const crc32 = (text) => {
  let crc = 0xffffffff;
  for (const c of text) {
    crc ^= c.charCodeAt(0);
    for (let k = 0; k < 8; k++) crc = crc & 1 ? (crc >>> 1) ^ 0xedb88320 : crc >>> 1;
  }
  return ((crc ^ 0xffffffff) >>> 0).toString(16).padStart(8, '0');
};

/**
 * A code in the shape of src/Laniakea/Configs/ShareCode.cs: CFG1-app-data-checksum.
 * The real menu also compresses the data, so these codes only work in the browser.
 */
export const makeCode = (app, settings) => {
  const data = btoa(JSON.stringify(settings)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
  return `CFG1-${app}-${data}-${crc32(data)}`;
};

/** The settings in a code made by makeCode. Throws an Error whose message is the menu's own. */
export const readCode = (app, text) => {
  const code = text.trim();
  const [prefix, id, ...rest] = code.split('-');
  if (prefix.toUpperCase() !== 'CFG1' || rest.length < 2) throw new Error("That isn't a config code.");
  if (id.toLowerCase() !== app.toLowerCase()) throw new Error('That code is for a different app.');
  const checksum = rest.pop();
  const data = rest.join('-');
  if (crc32(data) !== checksum.toLowerCase()) throw new Error('That code is damaged or cut off. Copy all of it again.');
  return JSON.parse(atob(data.replace(/-/g, '+').replace(/_/g, '/')));
};

const defaults = {
  enabled: true, fov: 42, range: [10, 120], burst: 3, mode: 0, target: 1, flags: [0, 1],
  key: 'Mouse 5', keyMode: 'Hold', colour: '#ff5c6c', name: 'operator', note: '', tags: ['sniper', 'night'], date: '2026-12-24', time: '20:30',
  volume: 0.8, showExtra: false, esp: true, espOpen: false, thickness: 2, boxColour: '#4fd6a4', unlock: false, locked: false,
  extra: 2, folded: false, after: true, zone: 'Head', radar: true, watermark: true,
  profileName: 'operator', tagline: 'local · session', picture: false,
};

// Name in the C# class, state key, and what a code may hold for it.
const shared = [
  ['Slider', 'fov', (x) => typeof x === 'number' && x >= 0 && x <= 180],
  ['Number', 'burst', (x) => Number.isInteger(x) && x >= 1 && x <= 20],
  ['Dropdown', 'mode', (x) => [0, 1, 2].includes(x)],
  ['Esp', 'esp', (x) => typeof x === 'boolean'],
];

let nextId = 4;

// ------------------------------------------------------------------ component

export default function Showcase() {
  const [v, setV] = useState(defaults);
  const set = (k) => (x) => setV((o) => ({...o, [k]: x}));
  const [page, setPage] = useState('Basics');
  const [tab, setTab] = useState('Rows');
  const [open, setOpen] = useState(true);
  const [unloaded, setUnloaded] = useState(false);
  const [query, setQuery] = useState('');
  const [preset, setPreset] = useState('Default');
  const [customAccent, setCustomAccent] = useState(null);
  const [waypoints, setWaypoints] = useState([
    {id: 1, name: 'Spawn', x: 12, y: 40},
    {id: 2, name: 'Bridge', x: 80, y: 22},
    {id: 3, name: 'Tower', x: 140, y: 65},
  ]);
  const [configs, setConfigs] = useState([
    {name: 'legit', start: true, data: {...defaults, fov: 12}},
    {name: 'rage', start: false, data: {...defaults, fov: 90, burst: 8}},
  ]);
  const [configName, setConfigName] = useState('');
  const [codeIn, setCodeIn] = useState('');
  const [toasts, setToasts] = useState([]);
  const [panelPos, setPanelPos] = useState(null);
  const [progress, setProgress] = useState(35);
  const searchRef = useRef(null);

  const toast = (text, kind = 'info') => {
    const id = Math.random();
    setToasts((t) => [...t.slice(-3), {id, text, kind}]);
    setTimeout(() => setToasts((t) => t.filter((x) => x.id !== id)), 2400);
  };

  useHotkey('Insert', () => !unloaded && setOpen((o) => !o));
  useHotkey('F1', () => {
    setV((o) => ({...o, enabled: !o.enabled}));
    toast(`Toggle ${v.enabled ? 'off' : 'on'}`);
  });
  useEffect(() => {
    const k = (e) => {
      if (e.ctrlKey && e.key.toLowerCase() === 'k' && searchRef.current && searchRef.current.closest('[data-showcase]')) {
        e.preventDefault();
        searchRef.current.focus();
      }
    };
    window.addEventListener('keydown', k);
    return () => window.removeEventListener('keydown', k);
  }, []);
  useEffect(() => {
    const t = setInterval(() => setProgress((p) => (p >= 100 ? 0 : p + 1)), 120);
    return () => clearInterval(t);
  }, []);

  const results = useMemo(() => {
    const q = query.trim().toLowerCase();
    return q ? searchRows.filter(([l, p]) => l.toLowerCase().includes(q) || p.toLowerCase().includes(q)).slice(0, 7) : [];
  }, [query]);

  const current = pages.find((p) => p.name === page);
  const go = (p) => {
    setPage(p);
    const pg = pages.find((x) => x.name === p);
    if (pg.tabs) setTab(pg.tabs[0]);
  };
  const vars = themeVars(presets[preset], customAccent);
  const groups = [...new Set(pages.map((p) => p.group))];
  const avatar = v.picture ? 'var(--v-mint)' : 'var(--v-surface3)'; // a colour stands in for the chosen picture
  const initials = (v.profileName || '?').slice(0, 2).toUpperCase();

  const shareCode = () => makeCode('Showcase', Object.fromEntries(shared.map(([name, key]) => [name, v[key]])));
  const applyCode = () => {
    try {
      const data = readCode('Showcase', codeIn);
      const known = shared.filter(([name, , valid]) => valid(data[name]));
      setV((o) => ({...o, ...Object.fromEntries(known.map(([name, key]) => [key, data[name]]))}));
      toast('Code applied', 'success');
      setCodeIn('');
    } catch (error) {
      toast(error.message, 'error');
    }
  };

  // ---------------------------------------------------------------- page bodies

  const body = {
    Basics: (
      <>
        <Card title="Values" icon="Sliders" width={300}>
          <Row label="Toggle" description="[Toggle] on a bool. F1 flips it.">
            <Toggle value={v.enabled} onChange={set('enabled')} hotkey="F1" />
          </Row>
          <Row label="Slider" description="[Slider(0, 180)] on a float">
            <Slider value={v.fov} onChange={set('fov')} min={0} max={180} format="0°" />
          </Row>
          <Row label="Range slider" description="[Slider] on a Vector2">
            <RangeSlider value={v.range} onChange={set('range')} min={0} max={300} step={5} suffix=" m" />
          </Row>
          <Row label="Number" description="[Number(1, 20)] on an int">
            <NumberBox value={v.burst} onChange={set('burst')} min={1} max={20} />
          </Row>
        </Card>
        <Card title="Choices" icon="Layers" width={300}>
          <Row label="Dropdown" description="[Dropdown(&quot;A&quot;, &quot;B&quot;, &quot;C&quot;)] on an int">
            <Dropdown options={['Closest enemy', 'Lowest health', 'Crosshair']} value={v.mode} onChange={set('mode')} />
          </Row>
          <Row label="Enum dropdown" description="[Dropdown] on an enum">
            <Dropdown options={['Head', 'Neck', 'Chest', 'Pelvis']} value={v.target} onChange={set('target')} />
          </Row>
          <Row label="Flags dropdown" description="[Dropdown] on a [Flags] enum">
            <Dropdown options={['Scoped', 'Flashed', 'Reloading', 'Airborne']} value={v.flags} onChange={set('flags')} multi />
          </Row>
        </Card>
      </>
    ),
    Input: (
      <>
        <Card title="Keys and colours" icon="Bolt" width={300}>
          <Row label="Keybind" description="Click, press a key. The mode button steps Hold / Toggle / Always / Off. Esc cancels; Backspace or a right-click clears.">
            <Keybind value={v.key} onChange={set('key')} mode={v.keyMode} onModeChange={set('keyMode')} />
          </Row>
          <Row label="Colour">
            <ColorPicker value={v.colour} onChange={set('colour')} />
          </Row>
          <Row label="Date">
            <DatePicker value={v.date} onChange={set('date')} />
          </Row>
          <Row label="Time">
            <TimePicker value={v.time} onChange={set('time')} />
          </Row>
        </Card>
        <Card title="Text" icon="User" width={300}>
          <Row label="Text">
            <TextBox value={v.name} onChange={set('name')} placeholder="Your name" />
          </Row>
          <Row label="Text area" tall>
            <TextArea value={v.note} onChange={set('note')} placeholder="Notes…" />
          </Row>
          <Row label="Text list" tall>
            <TextList value={v.tags} onChange={set('tags')} placeholder="Add a tag, Enter" />
          </Row>
        </Card>
      </>
    ),
    Display: (
      <>
        <Card title="Read-only" icon="Monitor" width={300}>
          <Row label="Progress">
            <Progress value={progress} max={100} suffix="%" />
          </Row>
          <Row label="Label">
            <Label>{v.enabled ? 'Running' : 'Stopped'}</Label>
          </Row>
          <Row label="Accent label">
            <Label accent>{v.fov}° field of view</Label>
          </Row>
          <Separator>Sound</Separator>
          <Row label="Volume" description="[Volume] also sets Sound.Master">
            <Slider value={v.volume} onChange={set('volume')} min={0} max={1} step={0.05} format="0%" />
          </Row>
          <Separator />
          <Row label="Version">
            <Label>1.0.0</Label>
          </Row>
        </Card>
        <Card title="Buttons" icon="Power" width={300}>
          <Row label="Plain">
            <Button onClick={() => toast('Plain button')}>Run</Button>
          </Row>
          <Row label="Accent">
            <Button kind="accent" onClick={() => toast('Saved', 'success')}>
              Save
            </Button>
          </Row>
          <Row label="Success">
            <Button kind="success" onClick={() => toast('Healed', 'success')}>
              Heal
            </Button>
          </Row>
          <Row label="Danger, confirm">
            <ConfirmButton onConfirm={() => toast('Everything wiped', 'error')} />
          </Row>
        </Card>
      </>
    ),
    'Rows & cards':
      tab === 'Rows' ? (
        <>
          <Card title="Hide or lock a row" icon="Layers" width={300}>
            <Row label="Show extra row" description="The next row has ShowIf = nameof(ShowExtraRow)">
              <Toggle value={v.showExtra} onChange={set('showExtra')} />
            </Row>
            {v.showExtra && (
              <Row label="Extra row" description="ShowIf = nameof(ShowExtraRow)">
                <Slider value={v.extra} onChange={set('extra')} min={1} max={6} />
              </Row>
            )}
            <Row label="Unlock row below" description="The next row has EnableIf = nameof(UnlockRowBelow)">
              <Toggle value={v.unlock} onChange={set('unlock')} />
            </Row>
            <Row label="Locked row" description="EnableIf = nameof(UnlockRowBelow)" disabled={!v.unlock}>
              <Toggle value={v.locked} onChange={set('locked')} />
            </Row>
          </Card>
          <Card title="Rows behind a gear" icon="Gear" width={300}>
            <Row label="ESP" cog cogOpen={v.espOpen} onCog={() => set('espOpen')(!v.espOpen)} description="Click the gear to see the rows with OptionsOf = nameof(Esp)">
              <Toggle value={v.esp} onChange={set('esp')} />
            </Row>
            {v.espOpen && (
              <div className={s.optionsBlock}>
                <Row label="Box colour">
                  <ColorPicker value={v.boxColour} onChange={set('boxColour')} />
                </Row>
                <Row label="Thickness">
                  <Slider value={v.thickness} onChange={set('thickness')} min={1} max={6} />
                </Row>
              </div>
            )}
          </Card>
        </>
      ) : (
        <>
          <Card title="Folded card" icon="Layers" width={300} collapsible collapsed>
            <Row label="Row in the folded card">
              <Toggle value={v.folded} onChange={set('folded')} />
            </Row>
          </Card>
          <Card title="Second column" icon="Sliders" width={300}>
            <Row label="This card">
              <Label>Column = 1</Label>
            </Row>
            <Separator>Separator</Separator>
            <Row label="Row below it">
              <Toggle value={v.after} onChange={set('after')} />
            </Row>
          </Card>
        </>
      ),
    'Aim point': (
      <Card width={300}>
        <ZonePicker value={v.zone} onChange={set('zone')} />
      </Card>
    ),
    Waypoints: (
      <Card title="Waypoints" icon="Globe" width={360}>
        <ListEditor
          items={waypoints}
          onChange={setWaypoints}
          titleOf={(w) => w.name}
          make={() => ({id: nextId++, name: 'New point', x: 0, y: 0})}
          rows={(w, set) => (
            <>
              <Row label="Name">
                <TextBox value={w.name} onChange={(x) => set('name', x)} />
              </Row>
              <Row label="X">
                <NumberBox value={w.x} onChange={(x) => set('x', Math.round(x))} min={0} max={200} />
              </Row>
              <Row label="Y">
                <NumberBox value={w.y} onChange={(x) => set('y', Math.round(x))} min={0} max={90} />
              </Row>
            </>
          )}
        />
      </Card>
    ),
    'Panels & HUD': (
      <>
        <Card title="Panels" icon="Radar" width={300}>
          <Row label="Radar panel" description="menu.Panels.Add(&quot;Radar&quot;, …). Drag it by its title.">
            <Toggle value={v.radar} onChange={set('radar')} />
          </Row>
          <Row label="Watermark">
            <Toggle value={v.watermark} onChange={set('watermark')} />
          </Row>
          <Row label="Menu">
            <Button onClick={() => setOpen(false)}>Close (Insert)</Button>
          </Row>
        </Card>
        <Card title="Notifications" icon="Bolt" width={300}>
          <Row label="Info">
            <Button onClick={() => toast('Game connected')}>Notify</Button>
          </Row>
          <Row label="Success">
            <Button kind="success" onClick={() => toast('Config saved', 'success')}>
              Notify
            </Button>
          </Row>
          <Row label="Error">
            <Button kind="danger" onClick={() => toast('Could not write the file', 'error')}>
              Notify
            </Button>
          </Row>
        </Card>
      </>
    ),
    Icons: (
      <Card title={`${iconNames.length} built-in icons`} icon="Picture" width={620}>
        <div className={s.iconGrid} style={{gridTemplateColumns: 'repeat(6, 1fr)', paddingBottom: 6}}>
          {iconNames.map((n) => (
            <div
              key={n}
              className={s.iconTile}
              onClick={() => {
                navigator.clipboard?.writeText(`Icon.${n}`);
                toast(`Copied Icon.${n}`, 'success');
              }}>
              <VIcon name={n} size={22} />
              {n}
            </div>
          ))}
        </div>
      </Card>
    ),
    Profile: (
      <Card title="Profile" icon="User" width={320}>
        <div style={{display: 'flex', justifyContent: 'center', margin: '4px 0 14px'}}>
          <span className={s.avatar} style={{width: 56, height: 56, fontSize: 20, background: avatar}}>
            {initials}
          </span>
        </div>
        <Row label="Name">
          <TextBox value={v.profileName} onChange={set('profileName')} placeholder="Your name" maxLength={24} />
        </Row>
        <Row label="Tagline">
          <TextBox value={v.tagline} onChange={set('tagline')} placeholder="A short line" maxLength={32} />
        </Row>
        <div style={{display: 'flex', gap: 6, padding: '6px 0'}}>
          <Button kind="accent" onClick={() => set('picture')(true)}>
            Choose picture
          </Button>
          {v.picture && <Button onClick={() => set('picture')(false)}>Remove</Button>}
        </div>
      </Card>
    ),
    Theme: (
      <Card title="Look" icon="Palette" width={560}>
        <div className={s.presetGrid}>
          {Object.entries(presets).map(([name, p]) => (
            <div
              key={name}
              className={clsx(s.preset, preset === name && s.presetOn)}
              onClick={() => {
                setPreset(name);
                setCustomAccent(null);
              }}>
              <div className={s.presetSwatch} style={{background: `linear-gradient(135deg, ${p.sidebar}, ${p.surface3})`}}>
                <i style={{background: p.accent}} />
              </div>
              {name}
            </div>
          ))}
        </div>
        <Row label="Accent" description="Themes.Dark.WithAccent(colour)">
          <ColorPicker value={customAccent ?? presets[preset].accent} onChange={setCustomAccent} />
        </Row>
      </Card>
    ),
    Configs: (
      <>
        <Card title="Configs" icon="Folder" width={330}>
          {configs.map((c) => (
            <div key={c.name} className={s.listItem}>
              <button
                type="button"
                className={s.iconBtn}
                title="Load at start"
                onClick={() => setConfigs((cs) => cs.map((x) => ({...x, start: x === c})))}
                style={{color: c.start ? '#ffcb6b' : undefined}}>
                ★
              </button>
              <span style={{flex: 1}}>{c.name}</span>
              <Button
                onClick={() => {
                  setV(c.data);
                  toast(`Loaded ${c.name}`, 'success');
                }}>
                Load
              </Button>
              <button type="button" className={s.iconBtn} onClick={() => setConfigs((cs) => cs.filter((x) => x !== c))} aria-label="Delete">
                ✕
              </button>
            </div>
          ))}
          <div style={{display: 'flex', gap: 8, marginTop: 8, marginBottom: 6}}>
            <TextBox value={configName} onChange={setConfigName} placeholder="New config name" />
            <Button
              kind="accent"
              disabled={!configName.trim()}
              onClick={() => {
                const name = configName.trim();
                setConfigs((cs) => [...cs.filter((x) => x.name !== name), {name, start: false, data: v}]);
                setConfigName('');
                toast(`Saved ${name}`, 'success');
              }}>
              Save
            </Button>
          </div>
        </Card>
        <Card title="Share code" icon="Globe" width={330}>
          <div className={s.codeOut}>{shareCode()}</div>
          <div style={{display: 'flex', gap: 8, margin: '10px 0 6px'}}>
            <Button
              onClick={() => {
                navigator.clipboard?.writeText(shareCode());
                toast('Code copied', 'success');
              }}>
              Copy
            </Button>
            <TextBox value={codeIn} onChange={setCodeIn} placeholder="Paste a CFG1 code" maxLength={400} />
            <Button kind="accent" onClick={applyCode}>
              Apply
            </Button>
          </div>
        </Card>
      </>
    ),
  };

  // ---------------------------------------------------------------- frame

  return (
    <div data-showcase>
      <p aria-live="polite">
        <strong>{page}:</strong> {pages.find((p) => p.name === page).about}
      </p>
      <Root className={s.gameBackdrop} style={{...vars, minHeight: 680}}>
        {v.watermark && !unloaded && (
          <div className={s.watermark}>
            <b>LANIAKEA UI</b> · 144 FPS · 20:30
          </div>
        )}
        {v.radar && !unloaded && <RadarPanel pos={panelPos} setPos={setPanelPos} waypoints={waypoints} />}

        {unloaded ? (
          <div className={s.closed} style={{height: 600}}>
            <span>The app has exited: settings saved, overlay closed.</span>
            <Button
              kind="accent"
              onClick={() => {
                setUnloaded(false);
                setOpen(true);
              }}>
              Start again
            </Button>
          </div>
        ) : !open ? (
          <div className={s.closed} style={{height: 600}}>
            <span>The menu is closed. Panels and the watermark keep drawing over the game.</span>
            <Button kind="accent" onClick={() => setOpen(true)}>
              Open menu (Insert)
            </Button>
          </div>
        ) : (
          <div className={clsx(s.window, s.showcaseWindow)} style={{margin: '0 auto', zIndex: 1, maxWidth: 860}}>
            <div className={s.side} style={{position: 'relative', display: 'flex', flexDirection: 'column', width: 192}}>
              <div className={s.brand}>
                <BrandMark /> LANIAKEA UI
              </div>
              <div className={s.search}>
                <input ref={searchRef} placeholder="Jump to…" value={query} onChange={(e) => setQuery(e.target.value)} />
                <span className={s.kbd}>Ctrl K</span>
              </div>
              {results.length > 0 && (
                <div className={s.results}>
                  {results.map(([label, p]) => (
                    <div
                      key={label}
                      className={s.result}
                      onClick={() => {
                        go(p);
                        setQuery('');
                      }}>
                      {label}
                      <div className={s.resultPage}>{p}</div>
                    </div>
                  ))}
                </div>
              )}
              <div className={s.scrollArea} style={{flex: 1, minHeight: 0, margin: '0 -4px', padding: '0 4px'}}>
                {groups.map((g) => (
                  <div key={g}>
                    <div className={s.group}>{g}</div>
                    {pages
                      .filter((p) => p.group === g)
                      .map((p) => (
                        <button type="button" key={p.name} className={clsx(s.nav, s.navButton, p.name === page && s.navActive)} onClick={() => go(p.name)}>
                          <VIcon name={p.icon} size={18} />
                          {p.name}
                        </button>
                      ))}
                  </div>
                ))}
              </div>
              <ExitButton onExit={() => setUnloaded(true)} />
              <div className={s.profileCard} onClick={() => go('Profile')} role="button" style={{marginTop: 8}}>
                <span className={s.avatar} style={{background: avatar}}>
                  {initials}
                </span>
                <span style={{fontSize: 'var(--v-body)', lineHeight: 1.4}}>
                  {v.profileName || 'Profile'}
                  <br />
                  <span style={{color: 'var(--v-ink3)', fontSize: 'var(--v-caption)', fontWeight: 500}}>{v.tagline}</span>
                </span>
              </div>
            </div>

            <div className={s.main} style={{position: 'relative', display: 'flex', flexDirection: 'column'}}>
              <div className={s.topBar} style={{position: 'relative'}}>
                <div className={s.crumb}>
                  {current.group} / {current.name}
                  {current.tabs ? ` / ${tab}` : ''}
                </div>
                <div className={s.pageTitle}>
                  {current.name}
                </div>
                {current.tabs && (
                  <div className={s.tabs}>
                    {current.tabs.map((t) => (
                      <button type="button" key={t} className={clsx(s.tab, t === tab && s.tabOn)} onClick={() => setTab(t)}>
                        {t}
                      </button>
                    ))}
                  </div>
                )}
                <button type="button" className={s.closeBtn} onClick={() => setOpen(false)} aria-label="Close">
                  ✕
                </button>
              </div>
              <div className={clsx(s.workspace, s.scrollArea)} style={{flex: 1, alignItems: 'flex-start', alignContent: 'flex-start'}}>
                {/* keyed, so that a card doesn't keep the folded state of the page before it */}
                <React.Fragment key={page + tab}>{body[page]}</React.Fragment>
              </div>
              <div className={s.footer}>
                <span>
                  Saved <b>settings.json</b>
                </span>
                <Button
                  onClick={() => {
                    setV(defaults);
                    toast('Reset to defaults');
                  }}>
                  Reset
                </Button>
              </div>
            </div>
          </div>
        )}
        <div className={s.toasts}>
          {toasts.map((t) => (
            <div key={t.id} className={clsx(s.toast, t.kind === 'success' && s.toastSuccess, t.kind === 'warn' && s.toastWarn, t.kind === 'error' && s.toastError)}>
              {t.text}
            </div>
          ))}
        </div>
        <div className={s.hint}>
          Insert shows / hides the menu · Ctrl K searches · F1 flips <i>Toggle</i> · hover a label for its attribute
        </div>
      </Root>
      <div className={s.pageCode}>
        <CodeBlock language="csharp" title={`C# for the “${page}” page`}>
          {code[page]}
        </CodeBlock>
      </div>
    </div>
  );
}

/** The sidebar's exit button: a second click after 300 ms and within three seconds confirms. */
function ExitButton({onExit}) {
  const [armedAt, setArmedAt] = useState(null);
  const armed = armedAt !== null;
  useEffect(() => {
    if (armedAt === null) return undefined;
    const t = setTimeout(() => setArmedAt(null), 3000);
    return () => clearTimeout(t);
  }, [armedAt]);
  return (
    <div className={s.unload} onClick={() => {
      const now = performance.now();
      if (!armed || now - armedAt > 3000) setArmedAt(now);
      else if (now - armedAt >= 300) onExit();
    }} role="button" style={{marginTop: 8, color: armed ? 'var(--v-danger)' : undefined}}>
      <span style={{display: 'flex', alignItems: 'center', gap: 6}}>
        <VIcon name="Power" size={14} /> {armed ? 'Confirm exit' : 'Exit app'}
      </span>
      {!armed && <span className={s.kbd}>END</span>}
    </div>
  );
}

function ConfirmButton({onConfirm}) {
  const [armed, setArmed] = useState(false);
  useEffect(() => {
    if (!armed) return undefined;
    const t = setTimeout(() => setArmed(false), 3000);
    return () => clearTimeout(t);
  }, [armed]);
  return (
    <Button
      kind="danger"
      onClick={() => {
        if (armed) {
          setArmed(false);
          onConfirm();
        } else setArmed(true);
      }}>
      {armed ? 'Click again' : 'Wipe'}
    </Button>
  );
}

function RadarPanel({pos, setPos, waypoints}) {
  const drag = useRef(null);
  const box = useRef(null);
  useEffect(() => {
    const move = (e) => drag.current && setPos({x: e.clientX - drag.current.dx, y: e.clientY - drag.current.dy});
    const up = () => (drag.current = null);
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', up);
    return () => {
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', up);
    };
  }, [setPos]);
  const [angle, setAngle] = useState(0);
  useEffect(() => {
    const t = setInterval(() => setAngle((a) => (a + 4) % 360), 40);
    return () => clearInterval(t);
  }, []);
  const rad = (angle * Math.PI) / 180;
  return (
    <div ref={box} className={s.panel} style={pos ? {left: pos.x, top: pos.y, width: 170} : {right: 28, top: 375, width: 170}}>
      <div
        className={s.panelTitle}
        onPointerDown={(e) => {
          const x = box.current.offsetLeft;
          const y = box.current.offsetTop;
          drag.current = {dx: e.clientX - x, dy: e.clientY - y};
        }}>
        Radar <VIcon name="Move" size={12} />
      </div>
      <svg viewBox="0 0 170 150" width="170" height="150">
        <circle cx="85" cy="75" r="62" fill="none" stroke="var(--v-line2)" />
        <circle cx="85" cy="75" r="36" fill="none" stroke="var(--v-line2)" />
        <path d="M85 13V137M23 75H147" stroke="var(--v-line)" />
        <line x1="85" y1="75" x2={85 + Math.cos(rad) * 62} y2={75 + Math.sin(rad) * 62} stroke="var(--v-accent2)" strokeOpacity="0.7" />
        {waypoints.map((w) => (
          <circle key={w.id} cx={30 + (w.x / 200) * 110} cy={30 + (w.y / 90) * 90} r="3" fill="var(--v-mint)" />
        ))}
        <circle cx="85" cy="75" r="3" fill="var(--v-accent)" />
      </svg>
    </div>
  );
}
