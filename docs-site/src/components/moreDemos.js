// Live demos for the component and feature pages that are not in demos.js.
// Each mirrors the C# snippet shown beside it on its page; the readout shows
// the field values that snippet would hold. All drawing comes from the shared
// base in ./Laniakea, so every demo looks like the real menu.
import React, {useEffect, useState} from 'react';
import clsx from 'clsx';
import useBaseUrl from '@docusaurus/useBaseUrl';
import {Stage, Card, Row, Toggle, Slider, Dropdown, Keybind, ColorPicker, Button, Window, Readout, VIcon, iconNames, useNotice, useHotkey, laniakeaStyles as s} from './Laniakea';
import {NumberBox, RangeSlider, TextBox, TextArea, TextList, DatePicker, TimePicker, Progress, Label, Separator, ZonePicker, ListEditor} from './Laniakea/more';
import {makeCode, presets, themeVars} from './Showcase';

const q = (text) => JSON.stringify(text);
const f = (n) => `${Math.round(n * 1000) / 1000}f`;
const vec4 = (hex) => {
  const n = parseInt(hex.slice(1), 16);
  const c = (v) => `${Math.round((v / 255) * 100) / 100}f`;
  return `new(${c(n >> 16)}, ${c((n >> 8) & 255)}, ${c(n & 255)}, 1f)`;
};
const pascal = (text) => text.replace(/(^|\s)(\w)/g, (_, __, c) => c.toUpperCase());

/** Short-lived notifications in the stage corner, like Laniakea UI's own (Info, Success, Error). */
function useToasts() {
  const [toasts, setToasts] = useState([]);
  const toast = (text, kind = 'info') => {
    const id = Math.random();
    setToasts((t) => [...t.slice(-3), {id, text, kind}]);
    setTimeout(() => setToasts((t) => t.filter((x) => x.id !== id)), 2400);
  };
  const view = (
    <div className={s.toasts}>
      {toasts.map((t) => (
        <div key={t.id} className={clsx(s.toast, t.kind === 'success' && s.toastSuccess, t.kind === 'warn' && s.toastWarn, t.kind === 'error' && s.toastError)}>
          {t.text}
        </div>
      ))}
    </div>
  );
  return [view, toast];
}

// ================================================================ structure

const aimGroups = [
  {name: 'Combat', pages: [{name: 'Aimbot', icon: 'Aim'}, {name: 'Triggerbot', icon: 'Crosshair'}]},
  {name: 'Visuals', pages: [{name: 'ESP', icon: 'Eye'}]},
  {name: 'Settings', pages: [{name: 'Configs', icon: 'Folder'}, {name: 'Theme', icon: 'Palette'}]},
];
const groupOf = (page) => aimGroups.find((g) => g.pages.some((p) => p.name === page))?.name ?? '';

export function PageDemo() {
  const [page, setPage] = useState('Aimbot');
  const [aim, setAim] = useState(true);
  const [delay, setDelay] = useState(80);
  const [esp, setEsp] = useState(true);
  const own = ['Aimbot', 'Triggerbot', 'ESP'];
  return (
    <Stage style={{flexDirection: 'column', alignItems: 'center'}}>
      <Window groups={aimGroups} active={page} onSelect={(p) => own.includes(p) && setPage(p)} crumb={`${groupOf(page)} / ${page}`} title={page}>
        {page === 'Aimbot' && (
          <Card title="Targeting" icon="Crosshair" width={292}>
            <Row label="Aimbot">
              <Toggle value={aim} onChange={setAim} />
            </Row>
          </Card>
        )}
        {page === 'Triggerbot' && (
          <Card title="Trigger" icon="Bolt" width={292}>
            <Row label="Delay">
              <Slider value={delay} onChange={setDelay} min={0} max={300} suffix=" ms" format="0" />
            </Row>
          </Card>
        )}
        {page === 'ESP' && (
          <Card title="Boxes" icon="Eye" width={292}>
            <Row label="ESP">
              <Toggle value={esp} onChange={setEsp} />
            </Row>
          </Card>
        )}
      </Window>
      <Readout title="menu" values={{'ShowPage(…)': q(page)}} />
    </Stage>
  );
}

export function TabDemo() {
  const [tab, setTab] = useState('Rifle');
  const [fov, setFov] = useState({Rifle: 8, Pistol: 20});
  const [smooth, setSmooth] = useState({Rifle: 6, Pistol: 3});
  return (
    <Stage style={{flexDirection: 'column', alignItems: 'center'}}>
      <Window groups={aimGroups.slice(0, 1)} active="Aimbot" crumb="Combat / Aimbot" title="Aimbot" tabs={['Rifle', 'Pistol']} tab={tab} onTab={setTab} footer={false}>
        <Card title={`${tab} aim`} icon="Crosshair" width={292}>
          <Row label="Field of view">
            <Slider value={fov[tab]} onChange={(v) => setFov({...fov, [tab]: v})} min={0} max={45} format="0°" />
          </Row>
          <Row label="Smoothing">
            <Slider value={smooth[tab]} onChange={(v) => setSmooth({...smooth, [tab]: v})} min={1} max={10} integer />
          </Row>
        </Card>
      </Window>
      <Readout values={{RifleFov: f(fov.Rifle), RifleSmoothing: smooth.Rifle, PistolFov: f(fov.Pistol), PistolSmoothing: smooth.Pistol}} />
    </Stage>
  );
}

export function SectionDemo() {
  const [esp, setEsp] = useState(true);
  const [boxes, setBoxes] = useState(true);
  const [names, setNames] = useState(false);
  const [radar, setRadar] = useState(false);
  const [range, setRange] = useState(120);
  return (
    <Stage>
      <Card title="ESP" icon="Eye" width={292}>
        <Row label="ESP" description="Its own row stays usable, so it can turn the card back on.">
          <Toggle value={esp} onChange={setEsp} />
        </Row>
        <Row label="Boxes" disabled={!esp}>
          <Toggle value={boxes} onChange={setBoxes} />
        </Row>
        <Row label="Names" disabled={!esp}>
          <Toggle value={names} onChange={setNames} />
        </Row>
        <Row label="Radar" description="Shows the Radar card while on (ShowIf).">
          <Toggle value={radar} onChange={setRadar} />
        </Row>
      </Card>
      {radar && (
        <Card title="Radar" icon="Radar" width={292}>
          <Row label="Range">
            <Slider value={range} onChange={setRange} min={20} max={300} suffix=" m" format="0" />
          </Row>
        </Card>
      )}
      <Card title="Advanced" icon="Gear" width={292} collapsed>
        <Row label="Debug overlay">
          <Toggle value={false} onChange={() => {}} />
        </Row>
      </Card>
      <Readout values={{Esp: esp, Boxes: boxes, Names: names, Radar: radar, RadarRange: f(range)}} />
    </Stage>
  );
}

export function SeparatorDemo() {
  const [boxes, setBoxes] = useState(true);
  const [thick, setThick] = useState(2);
  const [names, setNames] = useState(true);
  const [dist, setDist] = useState(false);
  return (
    <Stage>
      <Card title="ESP" icon="Eye" width={292}>
        <Row label="Boxes">
          <Toggle value={boxes} onChange={setBoxes} />
        </Row>
        <Row label="Thickness">
          <Slider value={thick} onChange={setThick} min={1} max={6} integer />
        </Row>
        <Separator>Text</Separator>
        <Row label="Names">
          <Toggle value={names} onChange={setNames} />
        </Row>
        <Separator />
        <Row label="Distance">
          <Toggle value={dist} onChange={setDist} />
        </Row>
      </Card>
      <Readout values={{Boxes: boxes, Thickness: thick, Names: names, Distance: dist}} />
    </Stage>
  );
}

// ================================================================ value controls

export function NumberDemo() {
  const [delay, setDelay] = useState(250);
  const [shots, setShots] = useState(3);
  return (
    <Stage>
      <Card title="Trigger" icon="Bolt" width={292}>
        <Row label="Delay">
          <NumberBox value={delay} onChange={setDelay} min={0} max={10000} step={50} suffix=" ms" />
        </Row>
        <Row label="Shots">
          <NumberBox value={shots} onChange={setShots} min={1} max={20} />
        </Row>
      </Card>
      <Readout values={{Delay: delay, Shots: shots}} />
    </Stage>
  );
}

export function KeybindDemo() {
  const [key, setKey] = useState('Mouse 5');
  const [mode, setMode] = useState('Hold');
  const [held, setHeld] = useState(false);
  const [toggled, setToggled] = useState(false);
  const code = key === 'None' ? 'None' : key.replace(' ', '');
  useEffect(() => {
    if (key === 'None') return undefined;
    const match = (e) => (e.type.startsWith('key') ? (e.key.length === 1 ? e.key.toUpperCase() : e.key) === key : `Mouse ${e.button + 1}` === key);
    const down = (e) => {
      if (!match(e)) return;
      setHeld(true);
      setToggled((t) => !t);
    };
    const up = (e) => match(e) && setHeld(false);
    window.addEventListener('keydown', down);
    window.addEventListener('keyup', up);
    window.addEventListener('mousedown', down);
    window.addEventListener('mouseup', up);
    return () => {
      window.removeEventListener('keydown', down);
      window.removeEventListener('keyup', up);
      window.removeEventListener('mousedown', down);
      window.removeEventListener('mouseup', up);
    };
  }, [key]);
  const active = key !== 'None' && (mode === 'Always' || (mode === 'Hold' && held) || (mode === 'Toggle' && toggled));
  return (
    <Stage>
      <Card title="Aimbot" icon="Aim" width={292}>
        <Row label="Aim key" description="Click, then press a key or mouse button. Esc cancels; Backspace or a right-click clears it.">
          <Keybind value={key} onChange={setKey} mode={mode} onModeChange={setMode} />
        </Row>
      </Card>
      <Readout values={{AimKey: `new(Key.${code}, BindMode.${mode})`, 'AimKey.IsActive': active}} />
    </Stage>
  );
}

export function ColorDemo() {
  const [box, setBox] = useState('#ff5c6c');
  const [glow, setGlow] = useState('#4fd6a4');
  return (
    <Stage>
      <Card title="ESP" icon="Eye" width={292}>
        <Row label="Box colour">
          <ColorPicker value={box} onChange={setBox} />
        </Row>
        <Row label="Glow colour">
          <ColorPicker value={glow} onChange={setGlow} />
        </Row>
      </Card>
      <Readout values={{BoxColour: vec4(box), GlowColour: vec4(glow)}} />
    </Stage>
  );
}

export function TextDemo() {
  const [mark, setMark] = useState('');
  const [notes, setNotes] = useState('');
  return (
    <Stage>
      <Card title="Overlay" icon="Monitor" width={292}>
        <Row label="Watermark">
          <TextBox value={mark} onChange={setMark} placeholder="LANIAKEA" maxLength={32} />
        </Row>
        <Row label="Notes" tall>
          <TextArea value={notes} onChange={setNotes} placeholder="Anything you want to remember…" />
        </Row>
      </Card>
      <Readout values={{Watermark: q(mark), Notes: q(notes)}} />
    </Stage>
  );
}

export function TextListDemo() {
  const [friends, setFriends] = useState(['Alice', 'Bob']);
  return (
    <Stage>
      <Card title="Friends" icon="User" width={292}>
        <Row label="Friends" tall>
          <TextList value={friends} onChange={setFriends} placeholder="Player name, Enter" />
        </Row>
      </Card>
      <Readout values={{Friends: `[${friends.map(q).join(', ')}]`}} />
    </Stage>
  );
}

export function DateTimeDemo() {
  const [date, setDate] = useState('2027-01-01');
  const [time, setTime] = useState('20:00');
  const [y, m, d] = date.split('-').map(Number);
  const [h, min] = time.split(':').map(Number);
  return (
    <Stage style={{minHeight: 330}}>
      <Card title="Licence" icon="Shield" width={292}>
        <Row label="Expires">
          <DatePicker value={date} onChange={setDate} />
        </Row>
        <Row label="Reminder">
          <TimePicker value={time} onChange={setTime} />
        </Row>
      </Card>
      <Readout values={{Expires: `new(${y}, ${m}, ${d})`, Reminder: `new(${h}, ${min})`}} />
    </Stage>
  );
}

export function VolumeDemo() {
  const [volume, setVolume] = useState(0.8);
  const [clicks, setClicks] = useState(true);
  return (
    <Stage>
      <Card title="Sound" icon="Sliders" width={292}>
        <Row label="Volume">
          <Slider value={volume} onChange={setVolume} min={0} max={1} step={0.05} format="0%" />
        </Row>
        <Row label="Click sounds">
          <Toggle value={clicks} onChange={setClicks} />
        </Row>
      </Card>
      <Readout values={{Volume: f(volume), 'Sound.Master': f(volume), ClickSounds: clicks}} />
    </Stage>
  );
}

// ================================================================ read-only and actions

export function ProgressLabelDemo() {
  const [running, setRunning] = useState(true);
  const [loaded, setLoaded] = useState(35);
  useEffect(() => {
    if (!running) return undefined;
    const t = setInterval(() => setLoaded((p) => (p >= 100 ? 0 : p + 1)), 120);
    return () => clearInterval(t);
  }, [running]);
  const status = running ? 'Loading maps' : 'Paused';
  return (
    <Stage>
      <Card title="Status" icon="Monitor" width={292}>
        <Row label="Loading">
          <Toggle value={running} onChange={setRunning} />
        </Row>
        <Row label="Loaded">
          <Progress value={loaded} max={100} suffix="%" />
        </Row>
        <Row label="Status">
          <Label accent={running}>{status}</Label>
        </Row>
      </Card>
      <Readout values={{Running: running, Loaded: f(loaded), Status: q(status)}} />
    </Stage>
  );
}

function ConfirmButton({onConfirm, children}) {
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
      {armed ? 'Click again' : children}
    </Button>
  );
}

export function ButtonDemo() {
  const [toasts, toast] = useToasts();
  const [revives, setRevives] = useState(0);
  const [last, setLast] = useState('—');
  const press = (name, text, kind) => {
    setLast(name);
    toast(text, kind);
  };
  useHotkey('F5', () => {
    setRevives((r) => r + 3);
    press('AddRevives', 'Revives added', 'success');
  });
  return (
    <Stage style={{minHeight: 260}}>
      <Card title="Player" icon="User" width={292}>
        <div style={{padding: '0 0 6px'}}>
          <button type="button" className={clsx(s.vbutton, s.vbuttonAccent)} style={{width: '100%', height: 28}} onClick={() => press('SaveLoadout', 'Loadout saved', 'success')}>
            Save loadout
          </button>
        </div>
        <Row label="Revives" description="Hotkey = Key.F5">
          <Button
            onClick={() => {
              setRevives((r) => r + 3);
              press('AddRevives', 'Revives added', 'success');
            }}>
            Add 3 · F5
          </Button>
        </Row>
        <Row label="Progress">
          <ConfirmButton
            onConfirm={() => {
              setRevives(0);
              press('Wipe', 'Progress wiped', 'error');
            }}>
            Wipe
          </ConfirmButton>
        </Row>
      </Card>
      <Readout values={{Revives: revives, 'last ButtonPressed.Name': q(last)}} />
      {toasts}
    </Stage>
  );
}

// Two sample crosshairs: a still drawing (the PNG) and a real animated GIF.
function CrosshairRing({size = 22}) {
  return (
    <svg viewBox="0 0 24 24" width={size} height={size} aria-hidden="true">
      <circle cx="12" cy="12" r="7" fill="none" stroke="var(--v-accent)" strokeWidth="1.6" />
      <path d="M12 2v5M12 17v5M2 12h5M17 12h5" stroke="var(--v-accent)" strokeWidth="1.6" strokeLinecap="round" />
      <circle cx="12" cy="12" r="1.4" fill="var(--v-ink)" />
    </svg>
  );
}

// A real animated GIF from static/img/picture/, like a file the user would pick.
function CrosshairGif({size = 22}) {
  const src = useBaseUrl('/img/picture/crosshair-pulse.gif');
  return <img src={src} width={size} height={size} alt="" style={{display: 'block', borderRadius: 2}} />;
}

const pictures = [
  {file: 'laniakea-Crosshair.png', Art: CrosshairRing},
  {file: 'laniakea-Crosshair.gif', Art: CrosshairGif},
];

export function PictureDemo() {
  const [pick, setPick] = useState(0);
  const picture = pick == null ? null : pictures[pick];
  return (
    <Stage>
      <Card title="Crosshair" icon="Crosshair" width={292}>
        <Row label="Crosshair">
          <span style={{display: 'flex', alignItems: 'center', gap: 6}}>
            <span
              style={{
                width: 26,
                height: 26,
                borderRadius: 4,
                border: '1px solid var(--v-line2)',
                background: 'var(--v-surface2)',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                flexShrink: 0,
              }}
              aria-label="Thumbnail">
              {picture && <picture.Art />}
            </span>
            <Button onClick={() => setPick(pick == null ? 0 : (pick + 1) % pictures.length)}>Choose</Button>
            <button type="button" className={s.iconBtn} disabled={!picture} onClick={() => setPick(null)} aria-label="Remove">
              ✕
            </button>
          </span>
        </Row>
      </Card>
      <div
        aria-label="OnDraw preview"
        style={{
          width: 292,
          height: 96,
          borderRadius: 8,
          border: '1px solid var(--v-line2)',
          background: 'radial-gradient(circle at 50% 60%, #2a2f3a 0%, #12141a 75%)',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          position: 'relative',
        }}>
        <span style={{position: 'absolute', left: 8, top: 6, fontSize: 11, opacity: 0.6, color: 'var(--v-ink)'}}>OnDraw · game view</span>
        {picture && <picture.Art size={32} />}
      </div>
      <Readout values={{Crosshair: picture ? q(picture.file) : 'null'}} />
    </Stage>
  );
}

export function ZonePickerDemo() {
  const [zone, setZone] = useState('Head');
  return (
    <Stage>
      <Card width={292}>
        <ZonePicker value={zone} onChange={setZone} heading="Aim point" zones={['Head', 'Chest', 'Arms', 'Legs']} />
      </Card>
      <Readout values={{AimZone: `Zone.${zone}`}} />
    </Stage>
  );
}

let nextPoint = 4;

export function ListOfDemo() {
  const [points, setPoints] = useState([
    {id: 1, name: 'Spawn', x: 12, y: 40},
    {id: 2, name: 'Bridge', x: 80, y: 22},
    {id: 3, name: 'Tower', x: 140, y: 65},
  ]);
  return (
    <Stage>
      <Card title="Waypoints" icon="Globe" width={320}>
        <ListEditor
          items={points}
          onChange={setPoints}
          max={6}
          titleOf={(w) => w.name}
          make={() => ({id: nextPoint++, name: 'New point', x: 0, y: 0})}
          rows={(w, set) => (
            <>
              <Row label="Name">
                <TextBox value={w.name} onChange={(x) => set('name', x)} />
              </Row>
              <Row label="X">
                <Slider value={w.x} onChange={(x) => set('x', x)} min={0} max={200} />
              </Row>
              <Row label="Y">
                <Slider value={w.y} onChange={(x) => set('y', x)} min={0} max={100} />
              </Row>
            </>
          )}
        />
      </Card>
      <Readout values={{Points: `[${points.map((p) => `{ Name = ${q(p.name)}, X = ${p.x}, Y = ${p.y} }`).join(', ')}]`}} />
    </Stage>
  );
}

export function ProfileDemo() {
  const [name, setName] = useState('operator');
  const [tagline, setTagline] = useState('local · session');
  const [picture, setPicture] = useState(null);
  const colours = ['var(--v-accent)', 'var(--v-mint)', 'var(--v-danger)'];
  const initials = (name || '?').slice(0, 2).toUpperCase();
  const avatar = (size) => (
    <span className={s.avatar} style={{width: size, height: size, fontSize: size * 0.33, background: picture == null ? 'var(--v-surface3)' : colours[picture]}}>
      {initials}
    </span>
  );
  return (
    <Stage>
      <Card title="Profile" icon="User" width={292}>
        <div style={{display: 'flex', gap: 12, alignItems: 'center', paddingBottom: 8}}>
          {avatar(56)}
          <div style={{display: 'flex', flexDirection: 'column', gap: 6, flex: 1}}>
            <TextBox value={name} onChange={setName} maxLength={16} />
            <TextBox value={tagline} onChange={setTagline} maxLength={24} />
          </div>
        </div>
        <div style={{display: 'flex', gap: 6, paddingBottom: 6}}>
          <Button onClick={() => setPicture(picture == null ? 0 : (picture + 1) % colours.length)}>Choose picture</Button>
          <Button onClick={() => setPicture(null)} disabled={picture == null}>
            Remove
          </Button>
        </div>
      </Card>
      <div className={s.profileCard} style={{width: 192, alignSelf: 'flex-start'}}>
        {avatar(40)}
        <span style={{display: 'flex', flexDirection: 'column', gap: 7}}>
          <span style={{fontSize: 'var(--v-body)'}}>{name || 'Profile'}</span>
          <span style={{fontSize: 'var(--v-caption)', fontWeight: 500, color: 'var(--v-ink2)'}}>{tagline}</span>
        </span>
      </div>
      <Readout values={{'Profile.Name': q(name), 'Profile.Tagline': q(tagline), 'Profile.Picture': picture == null ? 'null' : q('app-avatar.png')}} />
    </Stage>
  );
}

export function OptionsCogDemo() {
  const [esp, setEsp] = useState(true);
  const [open, setOpen] = useState(true);
  const [colour, setColour] = useState('#4fd6a4');
  const [thick, setThick] = useState(2);
  return (
    <Stage>
      <Card title="ESP" icon="Eye" width={292}>
        <Row label="ESP" cog cogOpen={open} onCog={() => setOpen(!open)} description="Click ⚙ to show the rows with OptionsOf = nameof(Esp)">
          <Toggle value={esp} onChange={setEsp} />
        </Row>
        {open && (
          <div className={s.optionsBlock}>
            <Row label="Box colour">
              <ColorPicker value={colour} onChange={setColour} />
            </Row>
            <Row label="Thickness">
              <Slider value={thick} onChange={setThick} min={1} max={6} integer />
            </Row>
          </div>
        )}
      </Card>
      <Readout values={{Esp: esp, BoxColour: vec4(colour), Thickness: thick}} />
    </Stage>
  );
}

// ================================================================ features

export function IconsDemo() {
  const [notice, notify] = useNotice();
  const shown = iconNames.filter((n) => n !== 'None');
  return (
    <Stage>
      <Card title={`${shown.length} built-in icons`} icon="Picture" width={620}>
        <div className={s.iconGrid} style={{gridTemplateColumns: 'repeat(6, 1fr)', paddingBottom: 6}}>
          {shown.map((n) => (
            <div
              key={n}
              className={s.iconTile}
              role="button"
              onClick={() => {
                navigator.clipboard?.writeText(`Icon.${n}`);
                notify(`Copied Icon.${n}`);
              }}>
              <VIcon name={n} size={22} />
              {n}
            </div>
          ))}
        </div>
      </Card>
      {notice}
    </Stage>
  );
}

export function NotifyDemo() {
  const [toasts, toast] = useToasts();
  const [text, setText] = useState('Config saved');
  const [kind, setKind] = useState(1);
  const kinds = ['Info', 'Success', 'Error'];
  return (
    <Stage style={{minHeight: 230}}>
      <Card title="Notify" icon="Bolt" width={292}>
        <Row label="Message">
          <TextBox value={text} onChange={setText} maxLength={40} />
        </Row>
        <Row label="Kind">
          <Dropdown options={kinds} value={kind} onChange={setKind} />
        </Row>
        <div style={{padding: '4px 0 6px'}}>
          <button type="button" className={clsx(s.vbutton, s.vbuttonAccent)} style={{width: '100%', height: 28}} onClick={() => toast(text || ' ', kinds[kind].toLowerCase())}>
            Show
          </button>
        </div>
      </Card>
      <Readout title="call" values={{'LaniakeaMenu.Notify(…)': `${q(text)}, NoticeKind.${kinds[kind]}`}} />
      {toasts}
    </Stage>
  );
}

export function ThemeDemo() {
  const [preset, setPreset] = useState('Default');
  const [accent, setAccent] = useState(null);
  const [esp, setEsp] = useState(true);
  const [fov, setFov] = useState(42);
  const [mode, setMode] = useState(0);
  const p = presets[preset];
  return (
    <Stage style={themeVars(p, accent)}>
      <Card title="Look" icon="Palette" width={292}>
        <Row label="Preset">
          <Dropdown
            options={Object.keys(presets)}
            value={Object.keys(presets).indexOf(preset)}
            onChange={(i) => {
              setPreset(Object.keys(presets)[i]);
              setAccent(null);
            }}
          />
        </Row>
        <Row label="Accent">
          <ColorPicker value={accent ?? p.accent} onChange={setAccent} />
        </Row>
      </Card>
      <Card title="Preview" icon="Eye" width={292}>
        <Row label="ESP">
          <Toggle value={esp} onChange={setEsp} />
        </Row>
        <Row label="Field of view">
          <Slider value={fov} onChange={setFov} min={0} max={180} format="0°" />
        </Row>
        <Row label="Target mode">
          <Dropdown options={['Closest enemy', 'Lowest health', 'Crosshair']} value={mode} onChange={setMode} />
        </Row>
      </Card>
      <Readout title="theme" values={{Preset: q(preset), Accent: vec4(accent ?? p.accent), Base: vec4(p.base), Surface3: vec4(p.surface3)}} />
    </Stage>
  );
}

export function SavingDemo() {
  const defaults = {fov: 42, immortality: false, folder: 'C:\\Logs'};
  const [saved, setSaved] = useState(defaults);
  const [live, setLive] = useState(defaults);
  const [notice, notify] = useNotice();
  const set = (k) => (v) => {
    setLive((o) => ({...o, [k]: v}));
    if (k !== 'immortality') setSaved((o) => ({...o, [k]: v}));
  };
  const restart = () => {
    setLive({...saved, immortality: defaults.immortality});
    notify('Restarted: loaded settings.json');
  };
  const code = makeCode('MyMenu', {Fov: live.fov});
  return (
    <Stage>
      <Card title="Player" icon="User" width={292}>
        <Row label="Field of view" description="Saved, shared">
          <Slider value={live.fov} onChange={set('fov')} min={0} max={180} format="0°" />
        </Row>
        <Row label="Immortality" description="[NotSaved]: back to false on every start">
          <Toggle value={live.immortality} onChange={set('immortality')} />
        </Row>
        <Row label="Log folder" description="[NotShared]: saved, but never in a share code">
          <TextBox value={live.folder} onChange={set('folder')} />
        </Row>
        <div style={{padding: '4px 0 6px'}}>
          <Button onClick={restart}>Restart the app</Button>
        </div>
      </Card>
      <Readout title="settings.json" values={{Fov: saved.fov, LogFolder: q(saved.folder), 'share code': code}} />
      {notice}
    </Stage>
  );
}

export function LogDemo() {
  const [lines, setLines] = useState([
    {t: '14:03:50', level: 'INFO ', text: 'Game connected'},
    {t: '14:03:51', level: 'WARN ', text: 'Get("Imortality"): the menu has no setting with that name. Did you mean "Immortality"?'},
  ]);
  const write = (level, text) => {
    const now = new Date();
    const t = [now.getHours(), now.getMinutes(), now.getSeconds()].map((n) => String(n).padStart(2, '0')).join(':');
    setLines((l) => [...l.slice(-7), {t, level, text}]);
  };
  // Colours of src/Laniakea/Builtin/LogPage.cs: Ink2, Accent2 for warnings, Danger for errors.
  const colour = {'INFO ': 'var(--v-ink2)', 'WARN ': 'var(--v-accent2)', ERROR: 'var(--v-danger)'};
  return (
    <Stage>
      <Card title="Write" icon="Bolt" width={260}>
        <Row label="Info">
          <Button onClick={() => write('INFO ', 'Config "legit" loaded')}>Log.Info</Button>
        </Row>
        <Row label="Warn">
          <Button onClick={() => write('WARN ', 'Game is slow to answer')}>Log.Warn</Button>
        </Row>
        <Row label="Error">
          <Button kind="danger" onClick={() => write('ERROR', 'IOException: the file is in use')}>Log.Error</Button>
        </Row>
      </Card>
      <Card title="Log" icon="Layers" width={420}>
        <div style={{fontFamily: 'var(--ifm-font-family-monospace)', fontSize: 11, lineHeight: '18px', paddingBottom: 6, minHeight: 150}}>
          {[...lines].reverse().map((l, i) => (
            <div key={`${l.t}-${i}-${l.text}`} style={{whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis', color: colour[l.level]}}>
              <span style={{color: 'var(--v-ink3)'}}>{l.t}</span>  {l.level}  {l.text}
            </div>
          ))}
        </div>
      </Card>
    </Stage>
  );
}

export function PanelDemo() {
  const [menuOpen, setMenuOpen] = useState(true);
  const [radar, setRadar] = useState(true);
  const [hud, setHud] = useState(true);
  useHotkey('Insert', () => setMenuOpen((o) => !o));
  const panel = (title, body, width) => (
    <div className={s.panel} style={{width, position: 'relative', zIndex: 1}}>
      <div className={s.panelTitle}>{title}</div>
      {body}
    </div>
  );
  return (
    <Stage style={{minHeight: 260}}>
      {menuOpen ? (
        <Card title="HUD" icon="Radar" width={292}>
          <Row label="Radar panel">
            <Toggle value={radar} onChange={setRadar} />
          </Row>
          <Row label="Shows when closed" description="radar.ShowsWhenClosed">
            <Toggle value={hud} onChange={setHud} />
          </Row>
          <div style={{padding: '4px 0 6px'}}>
            <Button onClick={() => setMenuOpen(false)}>Close the menu (Insert)</Button>
          </div>
        </Card>
      ) : (
        <div className={s.closed} style={{alignSelf: 'center'}}>
          <span>The menu is closed. Press Insert, or </span>
          <Button kind="accent" onClick={() => setMenuOpen(true)}>
            open it
          </Button>
        </div>
      )}
      {radar && (menuOpen || hud) &&
        panel(
          'Radar',
          <svg viewBox="0 0 160 160" width="160" height="160" style={{display: 'block', margin: '4px auto 8px'}}>
            <circle cx="80" cy="80" r="70" fill="none" stroke="var(--v-line2)" />
            <circle cx="80" cy="80" r="40" fill="none" stroke="var(--v-line2)" />
            <path d="M80 10 V150 M10 80 H150" stroke="var(--v-line)" />
            <circle cx="80" cy="80" r="3" fill="var(--v-accent2)" />
            <circle cx="112" cy="52" r="3" fill="var(--v-danger)" />
            <circle cx="50" cy="104" r="3" fill="var(--v-danger)" />
          </svg>,
          190,
        )}
      <Readout title="radar" values={{Visible: radar, ShowsWhenClosed: hud, 'menu.Visible': menuOpen}} />
    </Stage>
  );
}
