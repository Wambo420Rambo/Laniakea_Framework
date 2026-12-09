// Live demos used on the component pages. Each one mirrors a C# snippet shown
// beside it, and the readout shows the field values the snippet would hold.
import React, {useState} from 'react';
import {Stage, Card, Row, Toggle, Slider, Dropdown, Keybind, ColorPicker, Window, Readout, useNotice, useHotkey, laniakeaStyles as s} from './Laniakea';
import {ZonePicker} from './Laniakea/more';

// ---------------------------------------------------------------- [Toggle]

export function ToggleDemo() {
  const [esp, setEsp] = useState(false);
  const [names, setNames] = useState(true);
  const [notice, notify] = useNotice();
  const flipEsp = (v) => {
    setEsp(v);
    notify(`ESP ${v ? 'on' : 'off'}`);
  };
  useHotkey('F1', () => flipEsp(!esp));

  return (
    <Stage>
      <Card title="ESP" icon="eye">
        <Row label="ESP" description="Draws boxes around players.">
          <Toggle value={esp} onChange={flipEsp} hotkey="F1" />
        </Row>
        <Row label="Show names" disabled={!esp}>
          <Toggle value={names} onChange={setNames} />
        </Row>
      </Card>
      <Readout values={{Esp: esp, ShowNames: names}} />
      {notice}
    </Stage>
  );
}

// ---------------------------------------------------------------- [Slider]

export function SliderDemo() {
  const [fov, setFov] = useState(42);
  const [smooth, setSmooth] = useState(4);
  const [prediction, setPrediction] = useState(12);
  return (
    <Stage>
      <Card title="Aim">
        <Row label="Field of view">
          <Slider value={fov} onChange={setFov} min={0} max={180} format="0°" />
        </Row>
        <Row label="Smoothing">
          <Slider value={smooth} onChange={setSmooth} min={1} max={10} integer />
        </Row>
        <Row label="Prediction">
          <Slider value={prediction} onChange={setPrediction} min={0} max={50} step={2} suffix=" ms" format="0" />
        </Row>
      </Card>
      <Readout values={{Fov: `${fov}f`, Smoothing: smooth, Prediction: `${prediction}f`}} />
    </Stage>
  );
}

// ---------------------------------------------------------------- [Dropdown]

const modes = ['Closest enemy', 'Lowest health', 'Crosshair'];
const flags = ['Scoped', 'Flashed', 'Reloading'];
const flagNames = ['Scoped', 'Flashed', 'Reloading'];

export function DropdownDemo() {
  const [mode, setMode] = useState(0);
  const [picked, setPicked] = useState([0, 1]);
  const flagText = picked.length ? picked.map((i) => `EspFlags.${flagNames[i]}`).join(' | ') : 'EspFlags.None';
  return (
    <Stage style={{minHeight: 230}}>
      <Card title="Targeting">
        <Row label="Target mode">
          <Dropdown options={modes} value={mode} onChange={setMode} />
        </Row>
        <Row label="Show when">
          <Dropdown options={flags} value={picked} onChange={setPicked} multi />
        </Row>
      </Card>
      <Readout values={{Mode: `TargetMode.${modes[mode].replace(/ (\w)/g, (_, c) => c.toUpperCase()).replace(/^\w/, (c) => c.toUpperCase())}`, Flags: flagText}} />
    </Stage>
  );
}

// ---------------------------------------------------------------- custom controls

/** What StepperControl draws: the value centred in the row; a click adds one. */
function Stepper({value, onChange}) {
  return (
    <button type="button" className={s.stepper} onMouseDown={() => onChange(Math.min(value + 1, 99))}>
      {value}
    </button>
  );
}

export function CustomControlsDemo() {
  const [auto, setAuto] = useState(true);
  const [burst, setBurst] = useState(3);
  const [recoil, setRecoil] = useState(0.35);
  return (
    <Stage>
      <Card title="Weapon" icon="bolt">
        <Row label="Auto fire">
          <Toggle value={auto} onChange={setAuto} />
        </Row>
        <Row label="Burst" description="Custom control: StepperControl">
          <Stepper value={burst} onChange={setBurst} />
        </Row>
        <Row label="Recoil" description="Custom control: PercentControl">
          <Slider value={recoil} onChange={setRecoil} min={0} max={1} step={0.05} format="0%" />
        </Row>
      </Card>
      <Readout values={{AutoFire: auto, Burst: burst, Recoil: `${recoil}f`}} />
    </Stage>
  );
}

// ---------------------------------------------------------------- First menu

const vec4 = (hex) => {
  const n = parseInt(hex.slice(1), 16);
  const c = (v) => `${Math.round((v / 255) * 100) / 100}f`;
  return `new(${c(n >> 16)}, ${c((n >> 8) & 255)}, ${c(n & 255)}, 1f)`;
};

/** The menu the Settings class on the "First menu" page builds. */
export function FirstMenuDemo() {
  const [page, setPage] = useState('Aimbot');
  const [enabled, setEnabled] = useState(true);
  const [aimKey, setAimKey] = useState('Mouse 5');
  const [aimMode, setAimMode] = useState('Hold');
  const [fov, setFov] = useState(42);
  const [mode, setMode] = useState(0);
  const [zone, setZone] = useState('Head');
  const [boxes, setBoxes] = useState(true);
  const [colour, setColour] = useState('#ff5c6b');

  const groups = [
    {name: 'Combat', pages: [{name: 'Aimbot', icon: 'Aim'}]},
    {name: 'Visuals', pages: [{name: 'ESP', icon: 'Eye'}]},
    {name: 'Settings', pages: [{name: 'Configs', icon: 'Folder'}, {name: 'Theme', icon: 'Palette'}]},
  ];
  const values =
    page === 'Aimbot'
      ? {Enabled: enabled, AimKey: `new(Key.${aimKey.replace(' ', '')}, BindMode.${aimMode})`, Fov: `${fov}f`, TargetMode: mode, AimZone: `Zone.${zone}`}
      : {Boxes: boxes, BoxColour: vec4(colour)};

  return (
    <Stage style={{flexDirection: 'column', alignItems: 'center', marginBottom: 'var(--ifm-leading)'}}>
      <div style={{width: '100%', maxWidth: 800, display: 'flex'}}>
        <Window groups={groups} active={page} onSelect={(p) => (p === 'Aimbot' || p === 'ESP') && setPage(p)} crumb={`${page === 'ESP' ? 'Visuals' : 'Combat'} / ${page}`} title={page}>
          {page === 'Aimbot' ? (
            <div style={{display: 'flex', gap: 12, alignItems: 'flex-start'}}>
              <Card title="Targeting" icon="Crosshair" width={292}>
                <Row label="Aimbot">
                  <Toggle value={enabled} onChange={setEnabled} />
                </Row>
                <Row label="Aim key">
                  <Keybind value={aimKey} onChange={setAimKey} mode={aimMode} onModeChange={setAimMode} />
                </Row>
                <Row label="Field of view">
                  <Slider value={fov} onChange={setFov} min={0} max={180} format="0°" />
                </Row>
                <Row label="Target mode">
                  <Dropdown options={['Closest enemy', 'Lowest health', 'Crosshair']} value={mode} onChange={setMode} />
                </Row>
              </Card>
              <Card width={268}>
                <ZonePicker value={zone} onChange={setZone} zones={['Head', 'Chest', 'Arms', 'Legs']} />
              </Card>
            </div>
          ) : (
            <Card title="Boxes" icon="Eye" width={292}>
              <Row label="Boxes">
                <Toggle value={boxes} onChange={setBoxes} />
              </Row>
              <Row label="Box colour">
                <ColorPicker value={colour} onChange={setColour} />
              </Row>
            </Card>
          )}
        </Window>
      </div>
      <Readout values={values} />
    </Stage>
  );
}
