import React, {useRef, useState} from 'react';
import {Stage} from './Laniakea';
import b from './BridgeDemo.module.css';

const defaults = {LogTest: false, Speed: 1};

export function BridgeDemo() {
  const [values, setValues] = useState(defaults);
  const latest = useRef(defaults);
  const [connected, setConnected] = useState(true);
  const [lines, setLines] = useState([]);
  const nextId = useRef(0);

  function append(messages) {
    const added = messages.map(([direction, text]) => ({id: nextId.current++, direction, text}));
    setLines((previous) => [...previous, ...added].slice(-12));
  }

  function change(name, value) {
    // Match the native menu: pointer events that leave the setting unchanged
    // are not changes. Update the ref immediately for events in one render.
    if (latest.current[name] === value) return;
    latest.current = {...latest.current, [name]: value};
    setValues(latest.current);
    if (connected) append([['→', `set\t${name}\t${value}`]]);
  }

  function toggleConnection() {
    setConnected(!connected);
    if (connected) {
      append([['×', 'Connection closed. Game uses defaults.']]);
      return;
    }
    const {LogTest, Speed} = latest.current;
    append([
      ['←', 'hello\t3\t4812'],
      ['→', 'hello\t3'],
      ['→', `set\tLogTest\t${LogTest}`],
      ['→', `set\tSpeed\t${Speed}`],
      ['→', 'ready'],
    ]);
  }

  const game = connected ? values : defaults;
  return (
    <Stage>
      <div className={b.grid}>
        <section className={b.panel}>
          <h3>Menu settings</h3>
          <label className={b.row}>
            <span>Log test</span>
            <input type="checkbox" checked={values.LogTest} onChange={(e) => change('LogTest', e.target.checked)} />
          </label>
          <label className={b.speed}>
            <span className={b.row}>Speed <strong>{values.Speed}×</strong></span>
            <input type="range" min="1" max="3" step="1" value={values.Speed}
              onChange={(e) => change('Speed', e.target.valueAsNumber)} />
          </label>
          <div className={b.presets} aria-label="Set an exact speed">
            {[1, 2, 3].map((speed) => (
              <button key={speed} type="button" aria-pressed={values.Speed === speed}
                onClick={() => change('Speed', speed)}>{speed}×</button>
            ))}
          </div>
        </section>

        <section className={b.panel}>
          <h3>Game sees</h3>
          <p className={b.status}>{connected ? 'Connected' : 'Disconnected · defaults'}</p>
          <div className={b.row}>Log test <strong>{game.LogTest ? 'On' : 'Off'}</strong></div>
          <div className={b.row}>Speed <strong>{game.Speed}×</strong></div>
          <button type="button" onClick={toggleConnection}>{connected ? 'Disconnect' : 'Reconnect'}</button>
        </section>

        <section className={b.pipe}>
          <h3>Bridge messages</h3>
          <div className={b.wire} role="log" aria-label="Bridge messages">
            {lines.length === 0 && <span>Change a setting to see the message.</span>}
            {lines.map(({id, direction, text}) => (
              <div key={id}><span aria-hidden="true">{direction} </span>{text.replaceAll('\t', ' ')}</div>
            ))}
          </div>
        </section>
      </div>
    </Stage>
  );
}
