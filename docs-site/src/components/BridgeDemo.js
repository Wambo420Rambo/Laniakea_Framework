// Live demo for the Laniakea.Bridge page: the menu on the left, the lines on the
// pipe in the middle, the game and its plugin on the right.
import React, {useEffect, useRef, useState} from 'react';
import clsx from 'clsx';
import {Stage, Card, Row, Toggle, Slider, Button, formatNumber} from './Laniakea';
import {Label} from './Laniakea/more';
import b from './BridgeDemo.module.css';

let lineId = 0;

export function BridgeDemo() {
  // Menu side: the settings object.
  const [immortal, setImmortal] = useState(false);
  const [speed, setSpeed] = useState(1);
  // The pipe.
  const [connected, setConnected] = useState(true);
  const [lines, setLines] = useState([]);
  // Game side.
  const [health, setHealth] = useState(100);
  const [revives, setRevives] = useState(0);
  const [enemies, setEnemies] = useState(7);
  const [published, setPublished] = useState(7);
  const [menuNote, setMenuNote] = useState(null);
  const live = useRef({connected, immortal, speed});
  live.current = {connected, immortal, speed};

  const log = (dir, text) => setLines((ls) => [...ls.slice(-7), {id: lineId++, dir, text}]);

  // Every change in the menu crosses the pipe as a "set" line.
  const change = (name, setter, wire) => (value) => {
    setter(value);
    if (live.current.connected) log('down', `set\t${name}\t${wire(value)}`);
  };

  const press = () => {
    if (!connected) {
      setMenuNote({kind: 'error', text: "The game isn't connected."});
      return;
    }
    log('down', 'press\tAddRevives');
    setRevives((r) => r + 3); // link.On("AddRevives", ...) runs inside Poll
    setTimeout(() => {
      log('up', 'note\tSuccess\tRevives added');
      setMenuNote({kind: 'success', text: 'Revives added'});
    }, 250);
  };

  const plug = () => {
    if (connected) {
      setConnected(false);
      log('cut', 'pipe closed: MenuLost, every Get returns its fallback');
    } else {
      setConnected(true);
      log('up', 'hello\t2\t4812');
      log('down', 'hello\t2');
      log('down', `set\tImmortal\t${immortal}`);
      log('down', `set\tSpeed\t${formatNumber(speed, '0.0')}`);
      log('down', 'ready');
    }
  };

  // The game's update loop: link.Get(...) with fallbacks while disconnected.
  useEffect(() => {
    const t = setInterval(() => {
      const {connected: c, immortal: imm} = live.current;
      const godMode = c ? imm : false; // link.Get("Immortal", false)
      setHealth((h) => (godMode ? 100 : h <= 12 ? 100 : h - 6));
    }, 600);
    return () => clearInterval(t);
  }, []);

  // Every few seconds the enemy count changes and the plugin publishes it.
  useEffect(() => {
    const t = setInterval(() => {
      const n = 3 + Math.floor(Math.random() * 9);
      setEnemies(n);
      if (live.current.connected) {
        setPublished(n);
        log('up', `pub\tEnemies\t${n}`);
      }
    }, 3500);
    return () => clearInterval(t);
  }, []);

  useEffect(() => {
    if (!menuNote) return undefined;
    const t = setTimeout(() => setMenuNote(null), 1800);
    return () => clearTimeout(t);
  }, [menuNote]);

  const gameSpeed = connected ? speed : 1; // link.Get("Speed", 1f)
  const godMode = connected && immortal;

  return (
    <Stage>
      <div className={b.grid}>
      <div className={clsx(b.side, b.menu)}>
        <div className={b.caption}>Menu · .NET 10</div>
        <Card title="Player" icon="User" width={280}>
          <Row label="Immortal">
            <Toggle value={immortal} onChange={change('Immortal', setImmortal, String)} />
          </Row>
          <Row label="Speed">
            <Slider value={speed} onChange={change('Speed', setSpeed, (v) => formatNumber(v, '0.0'))} min={1} max={3} step={0.1} format="0.0" suffix="×" />
          </Row>
          <Row label="Add 3 revives">
            <Button kind="accent" onClick={press}>
              Press
            </Button>
          </Row>
          <Row label="Enemies" description="bridge.Value(&quot;Enemies&quot;, 0), published by the game">
            <Label accent>{connected ? `${published} enemies` : '0 enemies'}</Label>
          </Row>
        </Card>
        {menuNote && <div className={clsx(b.note, menuNote.kind === 'error' ? b.noteError : b.noteSuccess)}>{menuNote.text}</div>}
      </div>

      <div className={clsx(b.pipe)}>
        <div className={b.caption}>
          Pipe <code>Laniakea.Bridge.MyGame</code>
        </div>
        <div className={clsx(b.wire, !connected && b.wireCut)} aria-live="polite">
          {lines.length === 0 && <div className={b.empty}>Change something in the menu.</div>}
          {lines.map((l) => (
            <div key={l.id} className={clsx(b.line, b[l.dir])}>
              <span className={b.arrow}>{l.dir === 'down' ? '→' : l.dir === 'up' ? '←' : '✕'}</span>
              <span>{l.text.replaceAll('\t', ' ')}</span>
            </div>
          ))}
        </div>
        <button type="button" className={clsx(b.plug, !connected && b.plugOff)} onClick={plug}>
          {connected ? 'Pull the plug (close the menu)' : 'Start the menu again'}
        </button>
      </div>

      <div className={clsx(b.side, b.gameSide)}>
        <div className={b.caption}>Game · plugin with LaniakeaLink</div>
        <div className={b.game}>
          <div className={b.status}>
            <span className={clsx(b.dot, connected ? b.dotOn : b.dotOff)} />
            {connected ? 'link.Connected' : 'menu lost, fallbacks'}
          </div>
          <div className={b.stat}>
            <span>Health</span>
            <div className={b.bar}>
              <i style={{width: `${health}%`, background: godMode ? 'var(--v-mint)' : health < 35 ? 'var(--v-danger)' : 'var(--v-accent2)'}} />
            </div>
            <b>{health}</b>
          </div>
          <div className={b.stat}>
            <span>Revives</span>
            <b>{revives}</b>
          </div>
          <div className={b.stat}>
            <span>Time scale</span>
            <b>{formatNumber(gameSpeed, '0.0')}×</b>
          </div>
          <div className={b.stat}>
            <span>Enemies</span>
            <b>{enemies}</b>
          </div>
          <pre className={b.code}>{`Get("Immortal", false) → ${godMode}
Get("Speed", 1f)       → ${formatNumber(gameSpeed, '0.0')}`}</pre>
        </div>
      </div>
      </div>
    </Stage>
  );
}
